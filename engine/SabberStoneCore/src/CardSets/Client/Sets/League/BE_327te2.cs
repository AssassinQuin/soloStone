using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TomeTranslator
    {
        [LeagueCard("BE_327te2",134938, StandardModule = true)]
        internal static void StatsActor(Card card)
        {
 card.Implemented=true;
            card.Power=new Power { Enchant=new Enchant(Effects.Attack_N(0),Effects.Health_N(0)){UseScriptTag=true} };
        }
    }
}
