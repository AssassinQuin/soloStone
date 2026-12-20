using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 死亡守望者（YOP_012）：「亡语不会触发。」在场期间双方随从的亡语都不触发。实现走卡表自带的
    /// 附魔 YOP_012e「静逝无声」（把实体的 DEATHRATTLE 标签盖成 0，死亡结算的 HasDeathrattle 读到
    /// 就不发亡语；附魔的 Effect 写进 NativeTags/_data，光环的 AuraEffects 没有这个槽位）。扫挂的
    /// 时机用低频触发，绝不在死亡结算的路径上跑：自己被打出（AFTER_PLAY_CARD）、别的随从被召唤
    /// （SUMMON）和自己的回合开始（TURN_START）各扫一遍全战场，幂等，挂过的跳过。
    /// 近似：守望者进场时已经在场的老随从，要等下一次自己的回合开始才被压住（出场那一下不再额外
    /// 扫——召唤事件的触发器不认自己，见 Trigger.Validate 的 SUMMON 自体排除）；守望者离场后，场上
    /// 的附魔要等下一次自己的回合开始才摘掉；被沉默时本体还在场，附魔照旧。
    /// </summary>
    internal static class Deathwarden
    {
        internal const int DbfId = 61950;
        internal const string MuteId = "YOP_012e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bb4f2ab7f302）。
        [LeagueCard("YOP_012", 61950, Version = "bb4f2ab7f302")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.SUMMON) {
                        TriggerSource = TriggerSource.ALL_MINIONS,
                        SingleTask = new CustomTask(Sweep)
                    },
                    new Trigger(TriggerType.AFTER_PLAY_CARD) {
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = new CustomTask(Sweep)
                    },
                    new Trigger(TriggerType.TURN_START) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(Sweep)
                    },
                    new Trigger(TriggerType.TURN_START) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask(Reap)
                    })
            };
        }

        // 静逝无声（YOP_012e）：这张牌的亡语不会触发（纯附魔，摘掉走守望者的清账）。
        [LeagueCard("YOP_012e", 68064, Version = "56cf89f58b59")]
        internal static void ConfigureMute(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 0)) };
        }

        private static IEnumerable<Minion> Boards(Controller controller)
        {
            var board = controller.BoardZone.Interactable;
            var opponent = controller.Opponent?.BoardZone.Interactable ?? Array.Empty<Minion>();
            return board.Concat(opponent);
        }

        // 全战场扫挂：没挂的随从都挂一张静逝无声（幂等）。
        private static void Sweep(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            var enchant = Cards.FromId(MuteId);
            foreach (var minion in Boards(controller))
                if (minion.AppliedEnchantments?.All(e => e.Card.Id != MuteId) ?? true)
                    Generic.AddEnchantmentBlock(game, enchant, (IPlayable)source, minion);
        }

        // 清账：静逝无声的创建者（某一只守望者）不在场了，就把它挂的附魔摘掉。
        private static void Reap(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            foreach (var minion in Boards(controller))
                foreach (var enchantment in (minion.AppliedEnchantments ?? new List<Enchantment>())
                    .Where(e => e.Card.Id == MuteId && (e.Creator?.Zone?.Type != Zone.PLAY)).ToArray())
                    enchantment.Remove();
        }
    }
}
