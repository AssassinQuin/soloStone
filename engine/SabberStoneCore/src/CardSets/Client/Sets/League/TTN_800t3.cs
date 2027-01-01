using System;
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class GolgannethTheThunderer
    {

        // 沙加恩之怒（TTN_800t3，dbf 96913）：「抽三张过载牌。」照投资良机的 LeagueDraw.First：抽牌库里符合条件的
        // 第一张（没有符合条件的就停；抽满被烧掉的 LeagueDraw 自己挡）。
        // 近似：抽的是牌库顺序里最先的三张过载牌，不是从牌库的过载牌里随机挑三张（游戏里是否随机没有查到出处）。
        [LeagueCard("TTN_800t3", 96913, Version = "9fb8167aca4d")]
        internal static void ConfigureWrath(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                for (int i = 0; i < 3; i++)
                    if (LeagueDraw.First(c, p => p.Card[GameTag.OVERLOAD] > 0) == null) break;
            }) };
        }
    }
}
