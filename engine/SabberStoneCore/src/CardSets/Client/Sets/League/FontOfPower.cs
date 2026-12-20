using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 能量之泉（BT_021，dbf 56460）：1 费法术。「发现一张法师随从牌。如果你的牌库中没有随从牌，
    /// 改为保留全部三张牌。」结算时看牌库：有随从就开常规发现（法师随从池），选中的一张进手牌；
    /// 没有随从就不开选择（给空选项），收尾一步把池里的三张直接放进手牌（手牌满了按上限烧掉）。
    /// </summary>
    internal static class FontOfPower
    {
        internal const int DbfId = 56460;

        /// <summary>法师随从。</summary>
        internal static readonly OfflinePoolFilter MageMinionPool =
            new OfflinePoolFilter(classMode: PoolClassMode.Exact, exactClass: CardClass.MAGE, type: CardType.MINION);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 dba77fc799e8）。
        [LeagueCard("BT_021", 56460, Version = "dba77fc799e8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Suspendable("league/bt-021-font-of-power/v1",
                // 卡面说「发现」：选择按发现记，答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
                new DiscoverThenContinueTask((g, c, s, k) =>
                    c.DeckZone.Any(p => p.Card.Type == CardType.MINION) ? SampleMageMinions(g, c, s) : Array.Empty<Card>(),
                    DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) =>
                {
                    var chosen = k.Playables?.LastOrDefault();
                    if (chosen != null)
                    {
                        Generic.RemoveFromZone(c, chosen);
                        Generic.AddHandPhase(c, chosen);
                        return;
                    }
                    // 牌库里没有随从：发现会出的三张全部进手牌。
                    foreach (var minion in SampleMageMinions(g, c, s))
                        Generic.AddHandPhase(c, Entity.FromCard(c, minion));
                })) };
        }

        // 离线池按「能进哪个职业的牌组」记职业，中立牌列全职业，Exact 挡不住它们；
        // 这里在候选里再按卡表职业过滤，随机取三张不重复的法师随从。
        private static Card[] SampleMageMinions(Game game, Controller c, IEntity source)
        {
            var candidates = OfflineCardPools.Candidates(game, c.HeroClass, MageMinionPool, source.Card.AssetId)
                .Where(card => card.Class == CardClass.MAGE).ToList();
            var picks = new List<Card>(3);
            while (picks.Count < 3 && candidates.Count > 0)
            {
                int i = game.Random.Next(candidates.Count);
                picks.Add(candidates[i]);
                candidates.RemoveAt(i);
            }
            return picks.ToArray();
        }
    }
}
