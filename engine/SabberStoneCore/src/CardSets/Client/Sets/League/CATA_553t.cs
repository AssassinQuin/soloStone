using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Ebyssian
    {
        [LeagueCard("CATA_553t", 122872, StandardModule = true)]
        internal static void ConfigureDragon(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("CATA_553e", EntityType.CONTROLLER) };
        }
    }
}
