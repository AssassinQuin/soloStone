using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class NozdormuTheEternal
    {
        [LeagueCard("CS3_035", 66870, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（双方牌库都在才生效的 Start of Game 卡不生成）。
            StartOfGameRules.Declare(card, s => {
                s.Controller[NativeTailRules.NozdormuEnabled] = 1;
                s.Controller.Opponent[NativeTailRules.NozdormuEnabled] = 1;
            }, c => c.Opponent.DeckCards.Any(other => other.Id == "CS3_035"));
        }
    }
}
