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
    internal static partial class ShadowWordDevour
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7e12bc8b8dff）。
        [LeagueCard("AV_324", 70020, Version = "fc6b3275585d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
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
    }
}
