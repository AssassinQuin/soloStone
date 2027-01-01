using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Chronikar
    {
        [LeagueCard("END_006",121063, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                Generic.AddEnchantmentBlock(g,Cards.FromId("END_006e"),(IPlayable)s,c,2);
                Effects.Attack_N(3).ApplyTo(c.Hero,true);
            }) };
        }
    }
}
