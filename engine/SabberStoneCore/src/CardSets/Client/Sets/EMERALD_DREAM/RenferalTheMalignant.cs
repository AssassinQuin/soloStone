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
    internal static partial class RenferalTheMalignant
    {
        private static int Plays(IPlayable source) => source.Game.HistoryFacts.Query.Plays()
            .Count(f => f.ControllerId == source.Controller.Id && f.DefinitionKnown && f.DbfId == 114518);
        private static int Display(IPlayable source) => Math.Max(1, Plays(source) + (source.Zone == source.Controller.HandZone ? 1 : 0));
    }
}
