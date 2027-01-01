using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Wickerfang
    {
        [LeagueCard("CATA_139t4", 128062, StandardModule = true)]
        private static void Register_CATA_139t4(Card card) => ConfigureLeg(card);
    }
}
