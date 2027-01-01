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

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MarinTheManager
    {

        // 奇迹之杖（VAC_702t3）：抽三张牌，把它们（抽进手里的那些）的费用设为 1。抽到烧掉的不设。
        // 事实文本是「Set their Cost to (1)」：2024 年起从「降为 0」改的，按卡表现行文本写。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c6a4e7d50a05）。
        [LeagueCard("VAC_702t3", 114403, Version = "c6a4e7d50a05")]
        internal static void ConfigureWand(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DrawTask(true, 3),
                new FuncPlayablesTask(list => {
                    foreach (IPlayable drawn in list)
                        if (drawn.Zone == drawn.Controller.HandZone)
                            Effects.SetCost(1).ApplyTo(drawn);
                    return null;
                })) };
        }
    }
}
