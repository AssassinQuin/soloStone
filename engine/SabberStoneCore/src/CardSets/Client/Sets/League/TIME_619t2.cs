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
        [LeagueCard("TIME_619t2",120188, StandardModule = true)]
        internal static void Zandalar(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { PowerTask=new DecisionSpellTask("client/TIME_619t2/v1",
                new ISimpleTask[]{new DamageTask(2,EntityType.ENEMIES,true)}.Concat(Choice()).ToArray()) };
        }
    }
}
