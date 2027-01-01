using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Kithix
    {
        [LeagueCard("BE_090e2", 130759, StandardModule = true)]
 internal static void Discount(Card card) { card.Implemented=true;
            card.Power=new Power { Enchant=new Enchant(Effects.SetCost(1)) }; }
    }
}
