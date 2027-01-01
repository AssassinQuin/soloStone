using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DreamplannerZephrys
    {

        // 奢华之行（WORK_027t2，dbf 110821）：「Get 2 random cards that can potentially spend a lot of Mana.」
        // 池是卡页 Extravagant Tour 一列的 19 张；娜塔莉·塞林 EX1_198 有联赛定义行、没有行为（生成出来按白板走）。
        [LeagueCard("WORK_027t2", 110821, Version = "5135f28b857e")]
        internal static void ConfigureExtravagantTour(Card card) => ConfigureTour(card, ExtravagantTour);
    }
}
