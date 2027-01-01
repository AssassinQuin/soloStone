using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Nythendra
    {
        [LeagueCard("EDR_818",114307, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Tags[DeathContextRules.CaptureDeath] = 1;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                int count = Math.Min(c.BoardZone.FreeSpace, Math.Max(0,DeathContextRules.AttackAtDeath((IPlayable)s)));
                int position = Math.Min(((Minion)s).LastBoardPosition,c.BoardZone.SlotCount);
                for (int i=0;i<count && !c.BoardZone.IsFull;i++)
                    Generic.SummonBlock(g,(Minion)Entity.FromCard(c,Cards.FromId("EDR_818t")),position++,s);
            }) };
        }
    }
}
