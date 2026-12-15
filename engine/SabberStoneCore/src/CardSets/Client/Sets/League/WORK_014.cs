using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 恶魔交易（WORK_014，dbf 110767）：2 费恶魔猎手法术。「吸血 对一个随从造成$4点伤害。将一张法力值消耗大于或等于（5）点的随机恶魔牌置于你的牌库顶。」
    /// 规则出处（Hearthstone Wiki 的 Demonic Deal 页，2026-12-15 下载原页读过）：30.4.0（2024-09-10）加入，无改动；
    /// 页面没有备注一节。吸血（685）在定义标签里；伤害走 DamageTask（吃法强，$4），吸血在伤害落地处结算
    /// （Character.TakeDamage 读来源的 HasLifeSteal 回来源英雄）。目标要求随从（PlayReq，BT_025 的写法）。
    /// 随机恶魔是固定池：池=引擎已实现、可收集、费用大于等于 5 的恶魔随从（「一张随机恶魔牌」从玩家的收藏里出，
    /// 衍生物不在收藏里），直接随机取（game.Random + OnRandomHappened，心能提取者 Extract 的模板）；离线池的清单
    /// 只收离线发现类，这里不登记 OfflinePool。置顶走 DeckZone.PutOnTop（列表末端是下一次抽牌的位置，
    /// DarkGifts、探底 DredgeRules 同一条路），不打乱牌库。
    /// </summary>
    internal static class DemonicDeal
    {
        internal const int DbfId = 110767;

        [LeagueCard("WORK_014", DbfId, Version = "36dcef83eee1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(4, EntityType.TARGET, true),
                    new CustomTask((game, controller, source, target, stack) => {
                        Card[] pool = DemonPool();
                        if (pool.Length == 0) return;
                        Card pick = pool[game.Random.Next(pool.Length)];
                        game.OnRandomHappened(true);
                        controller.DeckZone.PutOnTop(Entity.FromCard(controller, pick));
                    }))
            };
        }

        // 池=引擎已实现的、可收集的、费用大于等于 5 的恶魔随从。proof 打印这个池并报告厚度。
        internal static Card[] DemonPool() => Cards.All.Where(c => c.Type == CardType.MINION && c.IsRace(Race.DEMON)
            && c.Cost >= 5 && c.Collectible && c.Implemented).ToArray();
    }
}
