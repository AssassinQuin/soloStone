using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class GraceOfTheGreatwolf
    {
        [LeagueCard("EDR_263", 115058, StandardModule = true)]
        internal static void Configure(Card card)
 { card.Implemented = true; card.Power = new Power(); }
        [LeagueCard("EDR_263a", 115497, StandardModule = true)]
        internal static void ConfigureDamage(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new DamageTask(4, EntityType.OP_HERO, true) };
        }
        [LeagueCard("EDR_263b", 115498, StandardModule = true)]
        internal static void ConfigureWolves(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new SummonTask("EDR_850pe",2) };
        }
    }
}
