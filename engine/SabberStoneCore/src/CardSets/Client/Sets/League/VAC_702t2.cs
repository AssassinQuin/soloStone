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

        // 托林的酒杯（VAC_702t2）：抽一张牌，用它的复制填满手牌。上游的 LOOT_998h 是同一张效果，照抄。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1e5c49861d08）。
        [LeagueCard("VAC_702t2", 114402, Version = "1e5c49861d08")]
        internal static void ConfigureGoblet(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DrawTask(true),
                new FuncPlayablesTask(list => {
                    if (list.Count == 0) return null;
                    IPlayable drawn = list[0];
                    Controller c = drawn.Controller;
                    for (int i = 0; i < c.HandZone.FreeSpace; i++)
                    {
                        IPlayable copy = Entity.FromCard(c, drawn.Card);
                        copy[GameTag.DISPLAYED_CREATOR] = drawn.Id;
                        c.HandZone.Add(copy);
                    }
                    return null;
                })) };
        }
    }
}
