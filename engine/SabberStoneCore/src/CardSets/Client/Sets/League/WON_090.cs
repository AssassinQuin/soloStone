using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class PebblyPage
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5983dd83ba90）。
        [LeagueCard("WON_090", 102632, Version = "5983dd83ba90")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                LeagueDraw.First(c, p => p.Card[GameTag.OVERLOAD] > 0);
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c.Hero);
            }) };
        }
    }
}
