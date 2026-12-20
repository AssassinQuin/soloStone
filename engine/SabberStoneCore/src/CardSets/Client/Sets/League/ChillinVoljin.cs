using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 惬意的沃金（VAC_957）：「猎人游客 战吼：选择 2 个随从。交换其属性值。」
    /// 第一个随从走战吼目标（编号记在这张沃金自己的标签里），第二个随从挂引擎的 GENERAL 选择
    /// 在场上的随从里挑（LeagueChoices.PickExisting，选项是原实体；目标那个不算在选项里）。
    /// 回答时选择还挂着（照液压压裂的读法），沃金还在场就按选择上的 SourceId 找回它；
    /// 两个随从各挂一张交换附魔（VAC_957e，攻、血两个脚本数值分别设成对方的攻、血，伤害清零）：
    /// 真实游戏里交换是附魔，沉默会还原。目标不在场上、或场上没有第二个随从，就什么都不换。
    /// </summary>
    internal static class ChillinVoljin
    {
        internal const int DbfId = 108887;
        internal const string SwapEnchantmentId = "VAC_957e";
        /// <summary>战吼目标（第一个随从）的实体编号，记在这张沃金的实体标签上（决策内部标签）。</summary>
        public const GameTag FirstTarget = (GameTag)32320;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7c2a0eb3513e）。
        [LeagueCard("VAC_957", 108887, Version = "7c2a0eb3513e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            LeagueChoices.AnswerBy(card, Resolve);
            card.Power = new Power {
                PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver)
            };
        }

        // 场上除目标以外的随从（两边的都算）；没有就不开选择。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
        {
            if (!(t is Minion first) || first.Zone != first.Controller.BoardZone) return;
            s[FirstTarget] = first.Id;
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            LeagueChoices.PickExisting(ctx, g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable)
                .Where(m => m != first && !m.Untouchable).ToArray(), Resolve);
        });

        // 回答后：目标（从沃金身上记的编号取）和选中的都在场上才换。
        // 注意选中的可能是对面的随从，所属者不能取 chosen 的（选择挂在施法者那边），取当前行动玩家。
        private static void Resolve(IPlayable chosen)
        {
            var game = chosen.Game;
            var controller = game.CurrentPlayer;
            var self = controller.Choice != null && game.IdEntityDic.TryGetValue(controller.Choice.SourceId, out var src)
                ? src as Minion : null;
            var first = self != null && game.IdEntityDic.TryGetValue(self[FirstTarget], out var ft) ? ft as Minion : null;
            var second = chosen as Minion;
            if (first == null || second == null || self == null
                || first.Zone != first.Controller.BoardZone || second.Zone != second.Controller.BoardZone) return;
            var swapEnchant = Cards.FromId(SwapEnchantmentId);
            // 两边的数值先抄下来再各挂附魔：第一张附魔改掉第一只之后，还照改前的数值给第二只挂。
            int firstAttack = first.AttackDamage, firstHealth = first.Health;
            int secondAttack = second.AttackDamage, secondHealth = second.Health;
            Generic.AddEnchantmentBlock(game, swapEnchant, self, first, secondAttack, secondHealth);
            Generic.AddEnchantmentBlock(game, swapEnchant, self, second, firstAttack, firstHealth);
        }

        /// <summary>交换附魔：攻击、生命上限两个脚本数值（num1、num2），各设成对方的。</summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3ff75757815b）。
        [LeagueCard("VAC_957e", 116212, Version = "3ff75757815b")]
        internal static void ConfigureSwapEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0)) { UseScriptTag = true }
            };
        }
    }
}
