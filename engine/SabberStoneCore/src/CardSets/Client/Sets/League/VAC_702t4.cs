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

        // 黄金狗头人（VAC_702t4）：3/6 嘲讽随从，战吼把手牌全部换成传说随从，它们少 1 费。
        // 换成的传说随从来自联赛的随机池（ChangeEntityTask 按类型和稀有度挑）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 df67bf04cbd3）。
        [LeagueCard("VAC_702t4", 114404, Version = "df67bf04cbd3")]
        internal static void ConfigureKobold(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new ChangeEntityTask(EntityType.HAND, CardType.MINION, CardClass.INVALID, Rarity.LEGENDARY)
                    .Process(g, c, s, t, k);
                foreach (IPlayable p in c.HandZone.ToArray())
                    Effects.ReduceCost(1).ApplyTo(p);
            }) };
        }
    }
}
