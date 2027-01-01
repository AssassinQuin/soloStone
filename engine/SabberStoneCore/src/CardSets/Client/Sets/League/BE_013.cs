using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CthunEyeOfTheEmpire
    {
        [LeagueCard("BE_013",132339, StandardModule = true, Version = "42552a97ec23")]
 internal static void Configure(Card card) { _ = CthunRules.OnBoardRecipe; card.Implemented = true; CthunRules.DeclareDiscountHolder(card); OldGodRules.DeclareQuadruples(card); }
    }
}
