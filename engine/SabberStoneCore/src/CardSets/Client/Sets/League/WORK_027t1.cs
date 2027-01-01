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

        // 简便之行（WORK_027t1，dbf 110820）：「Get 2 random cards that can potentially impact the enemy's battlefield.」
        // 池是卡页 Modest Tour 一列的 21 张传统配对卡牌；暗言术：毁 EX1_197 有联赛定义行、没有行为（生成出来按白板走）。
        [LeagueCard("WORK_027t1", 110820, Version = "344d58ab5099")]
        internal static void ConfigureModestTour(Card card) => ConfigureTour(card, ModestTour);
    }
}
