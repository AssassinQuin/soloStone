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
    internal static class Ozumat
    {
        [LeagueCard("TID_711", 75580, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.DeclareLayout(card, new[] { 0, 0, 0, 1, 2, 3 }, "TID_711t", "TID_711t2", "TID_711t3", "TID_711t4", "TID_711t5", "TID_711t6");
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,k) => {
                int count = c.BoardZone.Interactable.Count(m => m.Card.Id.StartsWith("TID_711t", StringComparison.Ordinal) && !m.IsDead);
                var enemies = c.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && !m.Untouchable).ToList();
                for (int i = 0; i < count && enemies.Count > 0; i++) {
                    int index = g.Random.Next(enemies.Count); enemies[index].Destroy(); enemies.RemoveAt(index);
                }
            }) };
        }

        [LeagueCard("TID_711t", 75581, StandardModule = true)]
        [LeagueCard("TID_711t2", 85862, StandardModule = true)]
        [LeagueCard("TID_711t3", 85863, StandardModule = true)]
        [LeagueCard("TID_711t4", 85864, StandardModule = true)]
        [LeagueCard("TID_711t5", 85865, StandardModule = true)]
        [LeagueCard("TID_711t6", 85866, StandardModule = true)]
        internal static void Token(Card card)
        {
 card.Implemented = true;
            card.Power = new Power();
        }
    }
}
