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

        // 挂起配方键一张卡一个（同一配方登记两次整张卡表起不来），行为一样。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 be3a30349a17）。
        [LeagueCard("GIFT_06", 103659, Version = "be3a30349a17")]
        internal static void Configure(Card card) => Configure(card, "league/gift-06/v1");
    }
}
