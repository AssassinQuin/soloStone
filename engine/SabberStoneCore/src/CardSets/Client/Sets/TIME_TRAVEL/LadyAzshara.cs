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
    internal static partial class LadyAzshara
    {
        private static OfflinePoolFilter Filter()=>OfflinePoolFilter.Random(type:CardType.SPELL);
        [OfflinePool("TIME_211",119928)]
        internal static PoolRequirement[] Pools()=>new[]{new PoolRequirement("well-spells",Filter(),new[]{"DRUID"})};
    }
}
