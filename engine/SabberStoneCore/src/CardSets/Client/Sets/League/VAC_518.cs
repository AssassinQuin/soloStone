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
    internal static partial class TortollanTraveler
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4c0ae41bcfd3）。
        [LeagueCard("VAC_518", 105892, Version = "4c0ae41bcfd3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                    var drawn = new EffectContext(g, c.Id, s.Id).DrawWhere(p =>
                        p is Minion && p.Card.Taunt && !p.Card.IsSameCardAs(s.Card));
                    if (drawn != null && drawn.Zone == c.HandZone)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_518e"), (IPlayable)s, drawn);
                })
            };
        }
    }
}
