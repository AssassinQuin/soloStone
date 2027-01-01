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
        // SW_039t 与上一张卡共用行为：转发包装，指纹钉 f83b346091fe。
        [LeagueCard("SW_039t", 64376, Version = "f83b346091fe")]
        internal static void Configure_SW039t(Card card) => Configure(card);
    }
}
