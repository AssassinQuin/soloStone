using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class CthunEyeOfTheEmpire
    {
        [LeagueCard("BE_013",132339, StandardModule = true, Version = "3a47bb4e27e2")]
 internal static void Configure(Card card) { _ = CthunRules.OnBoardRecipe; card.Implemented = true; CthunRules.DeclareDiscountHolder(card); OldGodRules.DeclareQuadruples(card); }
        [LeagueCard("BE_013t6",134968, StandardModule = true)]
 internal static void Glare(Card card) { card.Implemented = true; }
        // 四倍领域的厌憎（BE_013t2e2）：wiki 的 C'Thun, Eye of the Empire 页 article_notes——
        // 「Domain of C'Thun will give two other random friendly minions +8/+8」＝基础 +2/+2 的四倍。
        // 旧的 +6/+9 是按 ×3 折的，没有卡面或记录依据。
        [LeagueCard("BE_013t2e2",132341, StandardModule = true)]
        internal static void Domain(Card card) {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(8),Effects.Health_N(8)) };
        }
    }
}
