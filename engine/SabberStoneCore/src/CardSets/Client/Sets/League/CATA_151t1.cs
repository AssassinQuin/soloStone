using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AzsharaOceanLord
    {
        [LeagueCard("CATA_151t1", 125413, StandardModule = true)]
        private static void Register_CATA_151t1(Card card) => ConfigureTentacle(card);
    }
}
