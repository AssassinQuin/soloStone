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
        [LeagueCard("TIME_211",119928, StandardModule = true)]
 internal static void Configure(Card card) { card.Implemented=true; card.ExcludedFromGeneration = true; card.Power=new Power(); } // 生成排除：客户端 tag 2936（Fabled 特殊卡不生成）。
    }
}
