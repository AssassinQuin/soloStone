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
    internal static partial class GraveRune
    {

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
