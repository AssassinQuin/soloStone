using System;
using System.Collections.Generic;
using System.Linq;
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
    internal static partial class Ghuun
    {
        private static int Budget(IPlayable source)=>6+source.Game.HistoryFacts.Query.CompletedPlays()
            .Where(f=>f.ControllerId==source.Controller.Id && f.DefinitionKnown).Sum(f=>f.Definition.Materialize()[GameTag.COST_BLOOD]);
    }
}
