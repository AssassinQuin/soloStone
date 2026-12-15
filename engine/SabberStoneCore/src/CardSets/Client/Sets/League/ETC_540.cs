using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    /// 烟火技师（ETC_540，dbf 92235）：4 费 2/5 的中立随从。「在你施放一个法术后，随机将一张火焰法术牌置入你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Pyrotechnician 页，2026-12-15 下载原页读过）：卡面如上；页面没有备注一节，
    /// 补丁记录只有 26.0 加入、28.2.3 和 28.4.1 两次标准禁用/解禁，行为没有改动；生成的池页面写的是「Fire spells」。
    /// 「施放一个法术」按零售口径只认从手里打出的法术：AFTER_CAST 事件只在 Actions/PlayCard 的打牌路径上发，
    /// 效果施放（CastSpell）没有这个事件（SpellburstRules 注释同一条口径），TriggerSource.FRIENDLY 限定自己人。
    /// 「随机火焰法术」从固定池里取：卡表里可收集、派系是火焰（SPELL_SCHOOL，卡表 1635=2）、引擎有行为（Implemented）
    /// 的法术，按牌 ID 排序定住，game.Random 取一枚、OnRandomHappened(true) 记一笔（AnimaExtractor 的 Extract 同一模板）。
    /// 加进手牌走 Generic.AddHandPhase：手里满十张就在进手路上烧掉（引擎自己的规矩）。
    /// 池子薄厚由 card-ETC_540 打印并报告：它随「有行为的火焰法术」数量增长，不是定数。
    /// </summary>
    internal static class Pyrotechnician
    {
        internal const int DbfId = 92235;

        // 首次用时把池子物化成快照（卡表装载完之后才建局，这里读到的是完整注册表）；按 ID 排序让随机取牌对同一卡表稳定。
        private static readonly Lazy<Card[]> FireSpells = new Lazy<Card[]>(() => Cards.All
            .Where(p => p.Type == CardType.SPELL && p.Collectible && p.Implemented
                        && p[GameTag.SPELL_SCHOOL] == 2)
            .OrderBy(p => p.Id, StringComparer.Ordinal)
            .ToArray());

        internal static Card[] Pool => FireSpells.Value;

        [LeagueCard("ETC_540", DbfId, Version = "c701c9388f20")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_CAST) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Spell),
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    Card[] pool = Pool;
                    if (pool.Length == 0) return;
                    Card pick = pool[g.Random.Next(pool.Length)];
                    g.OnRandomHappened(true);
                    Generic.AddHandPhase(c, Entity.FromCard(c, pick,
                        new EntityData { { GameTag.DISPLAYED_CREATOR, s.Id } }));
                })
            } };
        }
    }
}
