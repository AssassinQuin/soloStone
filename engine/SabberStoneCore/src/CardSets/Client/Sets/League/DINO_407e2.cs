using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MirrexTheCrystalline
    {
        [LeagueCard("DINO_407e2", 121270, StandardModule = true)]
        internal static void ConfigureStats(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(4), Effects.SetCost(3)) };
        }
    }
}
