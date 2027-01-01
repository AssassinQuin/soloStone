using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Goldrinn
    {
        [LeagueCard("EDR_480e", 122477, StandardModule = true)]
        internal static void ConfigureFerocity(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant() };
        }
    }
}
