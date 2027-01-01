// 死亡骑士多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
﻿using System;
using System.Collections.Generic;
using System.Linq;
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

    // ------------------------------------------------------------------ TTN_450t/t2/t3 三种疫病

    /// <summary>
    /// 三种疫病都是「抽到时施放：受到2点伤害，再各做各的」，不吃法术强度（卡表机制 ImmuneToSpellpower）。
    /// 施法者是抽到它的人（HandEntryTask 的 controller）：
    /// 鲜血疫病（TTN_450t）为敌方英雄恢复2点；邪恶疫病（TTN_450t2）为你的对手召唤一个2/2的亡灵
    /// （卡表里没有这张衍生，用同数值的食尸鬼 ICC_900t 顶替，差异已记录）；
    /// 冰霜疫病（TTN_450t3）你的下一张牌法力值消耗增加（1）点（附魔 TTN_450e，写法同 REV_939e 的下一张牌减费）。
    /// </summary>
    internal static partial class Plagues
    {
      // TTN_450t
     // TTN_450t2
      // TTN_450t3
   // TTN_450e
       // ICC_900t

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8d7defaf07c8）。
        [LeagueCard("TTN_450t", 101924, Version = "8d7defaf07c8")]
        internal static void ConfigureBlood(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { HandEntryTask = StateTaskList.Chain(
                new DamageTask(2, EntityType.HERO),
                new HealTask(2, EntityType.OP_HERO)) };
        }
    }
}
