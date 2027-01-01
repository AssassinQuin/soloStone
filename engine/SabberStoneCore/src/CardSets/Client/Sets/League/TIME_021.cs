using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DoomsdayPrepper
    {
        [LeagueCard("TIME_021", 120179, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                if (OutcastRules.PlayedFromEdge((IPlayable)s))
                    Generic.AddEnchantmentBlock(g, Cards.FromId("BE_784e"), (IPlayable)s, c.Hero);
            }) };
        }
    }
}
