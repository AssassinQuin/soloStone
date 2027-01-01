using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class DisguisedDoctor
    {
        [LeagueCard("JAIL_442", 126255, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                using var shuffle = g.Facts.Shuffle(c.Id);
                for (int i = 0; i < 4 && !c.DeckZone.IsFull; i++)
                    c.DeckZone.AddGenerated(Cards.FromId("JAIL_443t"), s, shuffle: true);
            }) };
        }
        [LeagueCard("JAIL_442a", 126336, StandardModule = true)]
        [LeagueCard("JAIL_442b", 126337, StandardModule = true)]
        internal static void Side(Card card)
 { card.Implemented = true; card.Power = new Power(); }
    }
}
