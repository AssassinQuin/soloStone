using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DiscsOfNorgannon
    {
        [LeagueCard("BE_250t2", 131173, StandardModule = true)]
        internal static void ConfigureBottomOption(Card card) => ConfigureOption(card);
    }
}
