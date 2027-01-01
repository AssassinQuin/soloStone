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
        [LeagueCard("CATA_151", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            ColossalRules.Declare(card,"CATA_151t","CATA_151t1");
            card.Power = new Power { Aura = new Aura(AuraType.HERO,"CATA_151e") };
        }
    }
}
