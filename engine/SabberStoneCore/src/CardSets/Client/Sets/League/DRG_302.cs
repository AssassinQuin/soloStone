// DRG_302 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using System.Collections.Generic;
using System;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 墓地符文（DRG_302，dbf 54873）：4 费的牧师暗影法术。卡表文本「使一个随从获得“亡语：召唤该随从的两个复制。”」
    /// 规则出处（Hearthstone Wiki 的 Grave Rune 页，2026-12-19 下载原页读过）：备注一节只有一条——「Grave Rune's applied
    /// Deathrattle effect summons new copies of the target minion, rather than a strict copy with current enchantments」；
    /// 补丁记录：2021-03-25（Patch 20.0.0.77662）起法术派系是暗影（定义标签里已有 1635=6）。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册。
    /// 给目标挂墓地符文（DRG_302e）的附魔：引擎的附魔亡语路（Enchantment 里 DeathrattleTask 非空就点亮目标
    /// HasDeathrattle，到墓地才发，被沉默随附魔一起拆掉）。亡语召唤的两个复制是「新的复制」——附魔和临伤不带
    /// （wiki 的备注），走引擎自己的 SummonCopyTask：死者已在墓地，从卡定义生成新随从入场，场上满了就不召唤。
    /// 目标要求随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）：定义里没有出牌需求，在自己的 Configure 里补上。
    /// </summary>
    internal static class GraveRune
    {
        internal const int DbfId = 54873;
        internal const int EnchantDbfId = 55938;    // DRG_302e

        [LeagueCard("DRG_302", 54873, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new AddEnchantmentTask("DRG_302e", EntityType.TARGET) };
        }

        // 墓地符文（DRG_302e，dbf 55938）：「亡语：召唤本随从的两个复制。」定义在引擎自带的卡牌文件里、和卡表一致，
        // 没有带指纹的联赛行：挂无版本 [LeagueCard] 自动注册（阿努比萨斯之力 ULD_183e 同一条路）。
        // 亡语的 source 是进墓地的那个随从（引擎附魔亡语的入参约定），召唤它的两个新复制。
        [LeagueCard("DRG_302e", 55938)]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = ComplexTask.Create(
                new SummonCopyTask(EntityType.SOURCE),
                new SummonCopyTask(EntityType.SOURCE)) };
        }
    }
}
