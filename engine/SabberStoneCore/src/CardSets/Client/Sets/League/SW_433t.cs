using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SeekGuidance
    {

        [LeagueCard("SW_433t", StageTwoDbfId, Version = "a3b21d46303e")]
        internal static void ConfigureStageTwo(Card card) => QuestStep(card);
    }
}
