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
    internal static partial class JamSession
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e9f6ce77de6c）。
        [LeagueCard("JAM_013", 96628, Version = "e9f6ce77de6c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (!(t is Minion chosen) || chosen.Zone != c.BoardZone) return;
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, chosen);
                var ctx = new EffectContext(g, c.Id, s.Id, chosen.Id, stack);
                foreach (var minion in c.BoardZone.Interactable.Concat(c.Opponent.BoardZone.Interactable).ToArray())
                    if (minion != chosen)
                        ctx.Damage(minion.Id, 1, spellDamage: true);
            }) };
        }
    }
}
