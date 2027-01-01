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

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class FinalShowdown
    {
        // SW_039t3 与上一张卡共用行为：转发包装，指纹钉 17f5bb1f91f9。
        [LeagueCard("SW_039t3", 65243, Version = "782c989d14f6")]
        internal static void Configure_SW039t3(Card card) => Configure(card);
    }
}
