using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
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
    /// 顺水漂流（VAC_428，dbf 107776）：1 费法术。「选择一个随从。如果是敌方随从，将其冻结；
    /// 如果是友方随从，使其获得法术伤害+1。」法术伤害+1 走附魔 VAC_428e（SPELLPOWER +1，
    /// 法强在 Controller.CurrentSpellPower 里按随从的 SPELLPOWER 标签算）。
    /// </summary>
    internal static class GoWithTheFlow
    {
        internal const int DbfId = 107776;
        internal const int EnchantmentDbfId = 116919;   // VAC_428e 法术伤害+1

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                if (!(t is Minion target) || target.Zone != target.Controller.BoardZone) return;
                if (target.Controller == c.Opponent) target[GameTag.FROZEN] = 1;
                else Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_428e"), (IPlayable)s, target);
            }) };
        }

        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(GameTag.SPELLPOWER, EffectOperator.ADD, 1) };
        }
    }
}
