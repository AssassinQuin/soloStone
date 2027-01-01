using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CthunEyeOfTheEmpire
    {
        [LeagueCard("BE_013",132339, StandardModule = true, Version = "3a47bb4e27e2")]
 internal static void Configure(Card card) { _ = CthunRules.OnBoardRecipe; card.Implemented = true; CthunRules.DeclareDiscountHolder(card); OldGodRules.DeclareQuadruples(card); }
    }
}
