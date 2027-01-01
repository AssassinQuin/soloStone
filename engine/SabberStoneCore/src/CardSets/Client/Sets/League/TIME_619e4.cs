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
    internal static partial class TalanjiOfTheGraves
    {
        [LeagueCard("TIME_619e4",120192, StandardModule = true)]
        internal static void Pact(Card card)
        {
            card.Implemented=true; int index=Array.IndexOf(Pacts,card.Id);
            card.Power=new Power { Enchant=new Enchant(new Effect(Keywords[index],EffectOperator.SET,1)) };
        }
    }
}
