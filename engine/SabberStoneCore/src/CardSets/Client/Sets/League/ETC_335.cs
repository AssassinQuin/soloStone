using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LoveEverlasting
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f694da9795f9）。
        [LeagueCard("ETC_335", 90959, Version = "78664ef198e5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    if (c.AppliedEnchantments?.Any(e => e.Card.Id == EnchantmentId) == true) return;
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantmentId), (IPlayable)s, c);
                })
            };
        }
    }
}
