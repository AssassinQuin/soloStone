using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DiscsOfNorgannon
    {
        [LeagueCard("BE_250e", 129741, StandardModule = true)]
        internal static void ConfigureEffect(Card card)
        {
 card.Implemented = true;
            DrawReplacementRules.Declare(card); // 换抽附魔声明：正常抽牌被它顶替时，抽牌流按这个声明找它。
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("client/BE_250e/v1",
                new DiscoverThenContinueTask("BE_250t", "BE_250t2"),
                new CustomTask((g, c, s, t, stack) => {
                    if (!c.DeckZone.IsEmpty)
                        Generic.Draw(c, stack.Playables[0].Card.Id == "BE_250t2" ? c.DeckZone[0] : c.DeckZone.TopCard);
                })) };
        }
    }
}
