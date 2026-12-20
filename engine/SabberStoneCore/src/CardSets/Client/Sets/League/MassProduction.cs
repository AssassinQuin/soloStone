using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 批量生产（MIS_707，dbf 105539）：「抽两张牌。对你的英雄造成 $3 点伤害。将两张本牌的复制
    /// 洗入你的牌库。」$3 是面值带法强的写法，伤害照 $ 记号吃法强；两张复制是新实体
    /// （DISPLAYED_CREATOR 指向本牌），洗进牌库。
    /// </summary>
    internal static class MassProduction
    {
        internal const int DbfId = 105539;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 160d526e24af）。
        [LeagueCard("MIS_707", 105539, Version = "160d526e24af")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DrawTask(2),
                new DamageTask(3, EntityType.HERO, true),
                new CustomTask((g, c, s, t, k) => {
                    for (int i = 0; i < 2; i++)
                    {
                        var copy = Entity.FromCard(c, s.Card, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        Generic.ShuffleIntoDeck(c, s, copy);
                    }
                })) };
        }
    }
}
