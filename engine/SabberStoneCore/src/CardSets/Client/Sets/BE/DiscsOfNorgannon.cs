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
    internal static class DiscsOfNorgannon
    {
        [LeagueCard("BE_250", 129112, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                DrawReplacementRules.MoveSpellsToTop(c);
                if (c.AppliedEnchantments?.Any(e => e.Card.Id == "BE_250e") != true)
                    Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("BE_250e"));
            }) };
        }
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
        [LeagueCard("BE_250t2", 131173, StandardModule = true)]
        internal static void ConfigureBottomOption(Card card) => ConfigureOption(card);
        [LeagueCard("BE_250t", 131172, StandardModule = true)]
        internal static void ConfigureOption(Card card)
        {
 card.Implemented = true;
        }
    }
}
