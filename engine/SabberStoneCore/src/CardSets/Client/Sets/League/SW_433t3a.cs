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

        /// <summary>
        /// 净化的碎片（SW_433t3a，dbf 70897）：10 费法术，卡表文本「消灭敌方英雄。」摧毁的是敌方的英雄
        /// （EntityType.OP_HERO），死亡结算把对局收尾（Game.CheckDeadHeroes）。
        /// </summary>
        [LeagueCard("SW_433t3a", ShardDbfId, Version = "3a58f1628c19")]
        internal static void ConfigureShard(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_HERO) };
        }
    }
}
