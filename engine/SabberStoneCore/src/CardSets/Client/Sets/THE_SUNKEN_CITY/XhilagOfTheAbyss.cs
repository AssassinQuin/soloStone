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
    internal static partial class XhilagOfTheAbyss
    {
        internal static bool IsStalk(Minion m) => m.Card.Id == "TSC_219t" || m.Card.Id == "TSC_219t2" || m.Card.Id == "TSC_219t3" || m.Card.Id == "TSC_219t4";
    }
}
