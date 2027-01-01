using SabberStoneCore.Identity;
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
    internal static partial class TimethiefRafaam
    {
        [LeagueCard("TIME_005",119432, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented=true; card.ConsumesHistory=true;
            card.ExcludedFromGeneration = true; // 生成排除：客户端 tag 2936（Fabled+ 牌库变形特殊卡不生成）。
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,Progress);
            PoweredUp.Register(card,Ready);
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,k)=> { if(Remaining((IPlayable)s)==0) c.Opponent.Hero.Destroy(); }) };
        }
    }
}
