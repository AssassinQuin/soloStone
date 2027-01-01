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
    internal static partial class EliseTheNavigator
    {
        [LeagueCard("TLC_100t27e", 117840, StandardModule = true)]
        internal static void Enchant27e(Card card)
        {
            Supported(card); card.Power = new Power { Enchant = new Enchant(Effects.SetAttackHealth(3)) };
        }
    }
}
