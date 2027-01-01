using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TrolleyProblem
    {

        // 矿车（WW_437t，dbf 103464）：3 费 3/3 突袭，白板。
        [LeagueCard("WW_437t", TramDbfId, Version = "66ec541a583f")]
        internal static void ConfigureTram(Card card) => card.Implemented = true;
    }
}
