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
    internal static partial class KaldoreiCultivator
    {
        [LeagueCard("TIME_730e", 122835, StandardModule = true)]
        internal static void Buff(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Enchant=new Enchant(Effects.AttackHealth_N(5)) };
        }
    }
}
