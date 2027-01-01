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
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Shaladrassil
    {
        private static readonly HashSet<string> Ysera = new HashSet<string>(StringComparer.Ordinal) {
            "EX1_572", "VAN_EX1_572", "CORE_VAN_EX1_572", "CS3_033", "LEG_CS3_033", "DRG_320", "EDR_000", "Story_07_Ysera"
        };
    }
}
