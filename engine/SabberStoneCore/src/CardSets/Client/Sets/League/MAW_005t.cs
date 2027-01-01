// MAW_005 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Framester
    {

        // 衍生法术 遭遇栽赃：抽到时施放，过载（2）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 30058faef7f0）。
        [LeagueCard("MAW_005t", 86229, Version = "24bb92b07a55")]
        internal static void ConfigureFramed(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;   // 卡表精简行不带，补上（WW_372t 同一处）
            card.Tags[GameTag.OVERLOAD] = 2;         // 卡表行自带（overload 字段），点亮一次不依赖行
            card.HasOverload = true;                 // 这两个属性是装载时从行里的 215 推出来的，Configure 在那之后跑，
            card.Overload = 2;                       // 一并补上，行万一漏带 215 也不掉过载（OverloadBlock 读属性）
            card.Power = new Power { TopdeckTask = new CustomTask((g, c, s, t, k) => {
                if (s is Spell spell) Generic.CastSpell(c, g, spell, null, 0);
            }) };
        }
    }
}
