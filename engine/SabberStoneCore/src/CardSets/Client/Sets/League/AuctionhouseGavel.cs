using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 拍卖行木槌（SW_025）：2 费 1/3 的武器。「在你的英雄攻击后，使你手牌中一张战吼随从牌的
    /// 法力值消耗减少（1）点。」卡表文本没写选哪张；真实游戏是随机的
    /// （hearthstone.wiki.gg 的 Auctionhouse Gavel 词条标 Random）。减费走引擎的费用修正
    /// （CostRules.AddModifier，照解读手相的办法），永久减 1。
    /// </summary>
    internal static class AuctionhouseGavel
    {
        internal const int DbfId = 64214;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e1773058a62c）。
        [LeagueCard("SW_025", 64214, Version = "e1773058a62c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        var candidates = c.HandZone.Where(p => p.Card[GameTag.BATTLECRY] == 1).ToList();
                        if (candidates.Count == 0) return;
                        var chosen = candidates[g.Random.Next(candidates.Count)];
                        CostRules.AddModifier((Playable)chosen, EffectOperator.SUB, 1);
                    })
                }
            };
        }
    }
}
