using SabberStoneCore.Enchants;
using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 饮品侍者（VAC_461）：「亡语：随机获取一张饮品法术牌。（饮品可以饮用3次！）」
    /// 饮品池是联赛卡表里「还剩3杯」的三杯装法术的第一杯：麦芽岩浆（VAC_323）、银樽海韵（VAC_520）、
    /// 神圣佳酿（VAC_916）、「健康」饮品（VAC_951）。三杯的续杯逻辑在各自的卡上（VAC_520、VAC_916、
    /// VAC_951 本分支已有行为；VAC_323 在另一批登记）。手牌满就放不进去，那杯就没了。
    /// </summary>
    internal static class DrinkServer
    {
        internal const int DbfId = 109334;

        internal static readonly string[] Drinks = { "VAC_323", "VAC_520", "VAC_916", "VAC_951" };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b70b02bfe062）。
        [LeagueCard("VAC_461", 109334, Version = "b70b02bfe062")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                    if (c.HandZone.IsFull) return;
                    string drink = Drinks[g.Random.Next(Drinks.Length)];
                    Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(drink),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }));
                })
            };
        }
    }
}
