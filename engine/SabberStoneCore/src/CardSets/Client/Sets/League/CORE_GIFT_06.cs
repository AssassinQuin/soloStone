using SabberStoneCore.Enums;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ThrallsGift
    {
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 be3a30349a17）。
        [LeagueCard("CORE_GIFT_06", 110085, Version = "be3a30349a17")]
        internal static void ConfigureCore(Card card) => Configure(card, "league/core-gift-06/v1");
    }
}
