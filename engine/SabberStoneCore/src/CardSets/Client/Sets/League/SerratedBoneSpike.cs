using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    /// 锯齿骨刺（REV_939）：「对一个随从造成 $3 点伤害。如果该随从死亡，在本回合中，你的下一张牌法力值消耗减少（2）点。」
    /// $3：吃法术强度，目标必须是随从。伤害结算完目标已经致死，就给施法者挂上附魔 REV_939e，减费的那一段在附魔上。
    /// </summary>
    internal static class SerratedBoneSpike
    {
        internal const int DbfId = 77557;
        internal const int SerratedDbfId = 77568;     // REV_939e
        private const string SerratedId = "REV_939e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e70e76118b7f）。
        [LeagueCard("REV_939", 77557, Version = "e70e76118b7f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new DamageTask(3, EntityType.TARGET, true),
                new CustomTask((game, controller, source, target, stack) => {
                    if (!(target is Minion minion) || !minion.IsDead) return;
                    Generic.AddEnchantmentBlock(game, Cards.FromId(SerratedId), (IPlayable)source, controller);
                })) };
        }

        // REV_939e：「在本回合中，你使用的下一张牌法力值消耗减少（2）点。」
        // 照引擎里“下一张牌减费”的现成写法（FoxyFraud 的附魔 DMF_511e）：挂在控制器上的附魔带一个手牌光环，手里的牌都减（2）；
        // 本家打出下一张牌时撤掉附魔，其余的牌恢复原价。卡表里这张附魔带着“一回合”标签，回合结束时引擎自己撤掉。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d6f68014dc26）。
        [LeagueCard("REV_939e", 77568, Version = "d6f68014dc26")]
        internal static void ConfigureSerrated(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)),
                Trigger = new Trigger(TriggerType.PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
