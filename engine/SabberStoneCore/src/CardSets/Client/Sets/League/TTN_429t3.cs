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
    internal static partial class AmanThul
    {

        // 英雄视界（TTN_429t3，dbf 97107）：「召唤一个随机的 6 费随从，并使其获得嘲讽和生命偷取。」
        // 随机 6 费照引擎自己的随机随从任务（RandomMinionTask(GameTag.COST, 6)：本局随机池，泰坦不进池，
        // 满场时 SummonTask 自己停——随机的那只就召不出来）；嘲讽和生命偷取写在召唤实体自己的标签上
        // （照 Griftah、Nebula 给随从写 TAUNT 的写法）。
        [LeagueCard("TTN_429t3", 97107, Version = "1f2a4800e44f")]
        internal static void ConfigureHeroes(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new RandomMinionTask(GameTag.COST, 6),
                new CustomTask((g, c, s, t, k) => {
                    if (k?.Playables?.LastOrDefault() is Minion summoned)
                    {
                        summoned[GameTag.TAUNT] = 1;
                        summoned[GameTag.LIFESTEAL] = 1;
                    }
                }),
                new SummonTask()) };
        }
    }
}
