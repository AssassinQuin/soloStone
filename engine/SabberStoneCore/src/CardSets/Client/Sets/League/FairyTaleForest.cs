using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 童话林地（TOY_507）：地标（冷却数字来自卡表）。「抽一张战吼随从牌，其法力值消耗减少（1）点。」
    /// 激活时抽牌库里第一张战吼随从（LeagueDraw.First），抽到的减 1 费（永久费用修正）；
    /// 牌库里没有就不抽。
    /// </summary>
    internal static class FairyTaleForest
    {
        internal const int DbfId = 103332;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4e6b00800e82）。
        [LeagueCard("TOY_507", 103332, Version = "4e6b00800e82")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                LocationActivation = new LocationActivation {
                    Target = LocationTargetKind.None,
                    Task = new CustomTask((g, c, s, t, stack) =>
                    {
                        var drawn = LeagueDraw.First(c,
                            p => p.Card.Type == CardType.MINION && p.Card[GameTag.BATTLECRY] == 1);
                        if (drawn != null) CostRules.AddModifier((Playable)drawn, EffectOperator.SUB, 1);
                    })
                }
            };
        }
    }
}
