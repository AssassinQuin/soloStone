using SabberStoneCore.Actions;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class BulwarkOfAzzinoth
    {
        internal const int DbfId = 116718;
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e5622c5fb520）。
        [SabberStoneCore.CardSets.Client.Sets.League.LeagueCard("BT_781", 57721, Version = "e5622c5fb520")]
        [StandardCard("CORE_BT_781", DbfId)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[CombatRules.ReplaceHeroDamage] = 1;
        }
    }
}
