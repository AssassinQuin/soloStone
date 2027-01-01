using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ReanimateTheTerror
    {
        [LeagueCard("TLC_433t", 117707, StandardModule = true)]
        internal static void Tyrax(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, stack) => {
                if (c.BoardZone.IsFull) return;
                int position = EffectContext.DeathrattlePosition(c, s);
                var grave = (BoardObject)Entity.FromCard(c, Cards.FromId("TLC_433t2"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
                Generic.RemoveFromZone(c, grave);
                Generic.PlayLocation(c, g, grave, position, automatic: true);
            }) };
        }
    }
}
