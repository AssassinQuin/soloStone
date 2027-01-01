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

        // 紧凑之行（WORK_027t3，dbf 110822）：「Get 2 random cards that can potentially deal damage to the enemy hero.」
        // 池是卡页 Hectic Tour 一列的 19 张。
        [LeagueCard("WORK_027t3", 110822, Version = "5790eaaf86d1")]
        internal static void ConfigureHecticTour(Card card) => ConfigureTour(card, HecticTour);
    }
}
