using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 暗言术：噬（AV_324）：「选择一个随从。它从所有其他随从处各偷 1 点生命值。」
    /// 「其他随从」是两边的场上随从（引擎的 Interactable）；每个其他随从挂一张劣化（AV_324e3，减 1 生命的附魔），
    /// 选中的那张挂一张加生命附魔（AV_324e2，脚本数值是偷到的总数，一个附魔一次加完）。
    /// 生命被偷到 0 的随从当场死掉（照引擎的生命结算，走完整的死亡处理，亡语照发）。
    /// </summary>
    internal static class ShadowWordDevour
    {
        internal const int DbfId = 70020;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion chosen) || chosen.Zone != chosen.Controller.BoardZone) return;
                var others = g.Player1.BoardZone.Interactable.Concat(g.Player2.BoardZone.Interactable)
                    .Where(m => m != chosen && !m.Untouchable).ToArray();
                var inferior = Cards.FromId("AV_324e3");
                foreach (var other in others)
                    Generic.AddEnchantmentBlock(g, inferior, (IPlayable)s, other);
                Generic.AddEnchantmentBlock(g, Cards.FromId("AV_324e2"), (IPlayable)s, chosen, others.Length);
                // 被偷到 0 点的当场死亡，走完整的死亡结算。
                foreach (var other in others.Where(m => m.Health <= 0).ToArray())
                    other.ToBeDestroyed = true;
                if (others.Any(m => m.ToBeDestroyed)) g.DeathProcessingAndAuraUpdate();
            }) };
        }

        /// <summary>被选中那张的加生命附魔：脚本数值 1 是偷到的总量。</summary>
        internal static void ConfigureSuperior(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddHealthScriptTag };
        }

        /// <summary>其他随从的减生命附魔：固定减 1。</summary>
        internal static void ConfigureInferior(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(-1)) };
        }
    }
}
