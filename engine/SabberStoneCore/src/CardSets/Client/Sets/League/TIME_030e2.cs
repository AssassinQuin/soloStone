using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Divergence
    {
        [LeagueCard("TIME_030e2", 123013, StandardModule = true)]
        internal static void StatsHalf(Card card) { card.Implemented = true; card.Power = new Power {
            Enchant = new Enchant(Effects.SetAttackHealth(0)) { UseScriptTag = true } }; }
    }
}
