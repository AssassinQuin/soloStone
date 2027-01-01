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
    internal static partial class Broxigar
    {
        [LeagueCard("TIME_020",120074, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled 开局消失的特殊卡不生成）。
            StartOfGameRules.Declare(card,FabledRules.Vanish,neverOpening:true);
        }
    }
}
