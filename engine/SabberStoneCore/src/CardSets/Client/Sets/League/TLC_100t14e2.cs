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
        [LeagueCard("TLC_100t14e2", 117783, StandardModule = true)]
        internal static void Enchant14e2(Card card)
        {
            Supported(card); card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) { IsOneTurnEffect = true } };
        }
    }
}
