using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TimelooperToki
    {
        [LeagueCard("TIME_861", 119741, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                var tracker = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("TIME_861e1"));
                for (int i = 0; i < 3; i++) {
                    var spell = OfflineCardPools.Pick(g, Pool(), c.HeroClass, s.Card.AssetId);
                    tracker[(GameTag)((int)First + i)] = spell == null ? -1 : Generic.DrawCard(c, spell).Id;
                }
            }) };
        }
    }
}
