using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DeepminerBrann
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 81117ea66a1a）。
        [LeagueCard("DEEP_020", 104528, Version = "81117ea66a1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (DeckStartedWithNoDuplicates(c))
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c);
            }) };
        }
    }
}
