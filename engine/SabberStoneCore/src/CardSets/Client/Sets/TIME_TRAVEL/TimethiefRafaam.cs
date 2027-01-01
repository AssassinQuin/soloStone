using SabberStoneCore.Identity;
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
    internal static partial class TimethiefRafaam
    {
        private static bool Family(Card c)=>c.Id=="TIME_005" || FabledRules.Bundle("TIME_005").Contains(c.Id) || c.Id=="TIME_005t9t";
        private static int Remaining(IPlayable p)=>9-p.Game.HistoryFacts.Query.Plays().Where(f=>f.ControllerId==p.Controller.Id && f.DefinitionKnown)
            .Select(f=>f.Definition.ReadDefinition().Id).Where(id=>FabledRules.Bundle("TIME_005").Contains(id)).Distinct().Count();
        private static bool Ready(IPlayable p)=>Remaining(p)==0;
        // SDN1 is progress (ENTITY_TAG_THRESHOLD 2459=2, 2460=9 -> client prints 9-SDN1 left, Ready at >= 9), not remaining.
        private static int Progress(IPlayable p)=>9-Remaining(p);
        private static bool HoldingOther(IPlayable p)=>p.Controller.HandZone.Any(other=>other.Id!=p.Id && Family(other.Card));
        private static int PlayedFamily(IPlayable p)=>p.Game.HistoryFacts.Query.Plays().Count(f=>f.ControllerId==p.Controller.Id && f.DefinitionKnown && Family(f.Definition.ReadDefinition()));
        private static bool HasPlayedFamily(IPlayable p)=>PlayedFamily(p)>0;
    }
}
