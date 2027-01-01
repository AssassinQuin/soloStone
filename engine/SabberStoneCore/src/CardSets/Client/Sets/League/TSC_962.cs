using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Gigafin
    {
        [LeagueCard("TSC_962", 74741, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 1 }, "TSC_962t");
            card.Power = new Power {
                PowerTask = new CustomTask((g,c,s,t,k) => {
                    var victims = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.Untouchable).ToArray();
                    foreach (var victim in victims) PayloadRules.StoreCard(s, Food, victim.Card);
                    foreach (var victim in victims) victim.Destroy();
                }),
                DeathrattleTask = new CustomTask((g,c,s,t,k) => {
                    foreach (var food in PayloadRules.Entries(s, Food)) {
                        if (c.Opponent.BoardZone.IsFull) break;
                        var copy = (Minion)Entity.FromCard(c.Opponent, food.Card);
                        Generic.SummonBlock(g, copy, -1, s);
                    }
                }) };
        }
    }
}
