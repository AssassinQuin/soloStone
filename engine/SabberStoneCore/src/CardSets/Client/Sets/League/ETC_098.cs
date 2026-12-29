// ETC_098 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狼人场务（ETC_098，dbf 91511）：3 费 3/4 的中立稀有随从，卡表文本「战吼：为你的对手召唤一个0/3的乐器箱。
    /// （打破乐器箱可以获得一张随机武器牌！）」
    /// 规则出处（Hearthstone Wiki 的 Worgen Roadie 页，2026-12-20 下载原页读过）：卡面「Battlecry: Summon a 0/3
    /// Instrument Case for your opponent. (Break it for a random weapon!)」；页面没有备注一节，补丁记录只有
    /// 「Patch 26.0.0.170824 (2023-04-04): Added.」
    /// 乐器箱（ETC_098t，dbf 94860）：2 费 0/3 的中立衍生物，「亡语：随机将一张武器牌置入你对手的手牌。」
    /// （Hearthstone Wiki 的 Instrument Case 页，2026-12-20 下载原页读过：卡面如上；页面备注写明「the generated
    /// weapon goes to your opponent's hand」，生成池是「Weapon cards」；补丁只有 26.0 加入。）「你对手的手牌」
    /// 以乐器箱的视角读：箱子归对手，武器进的是狼人场务玩家自己的手牌——对手打破箱子，场务这边得武器。
    /// 召唤照 VAC_533 食物大战的写法：先看对手战场 IsFull，满了整段不发生；再 Entity.FromCard + SummonBlock。
    /// 随机武器从卡表里可收集、引擎有行为（Implemented）的武器里取，按牌 ID 排序定住，game.Random 取一枚、
    /// OnRandomHappened(true) 记一笔（ETC_540 烟火技师的同一模板）；来路记 RandomCard（类型=武器），
    /// 世界抽样照同一个池重抽。手牌满了武器在进手路上烧掉（AddHandPhase 的规矩）。池子薄厚由 card-ETC_098
    /// 打印并报告：它随「有行为的武器」数量增长，不是定数。
    /// 衍生物的两行（ETC_098t）还没有进 facts/league/tokens.txt：等行生成后补 [LeagueCard]
    /// register(CaseDbfId, CaseId, ConfigureCase)。
    /// </summary>
    internal static class WorgenRoadie
    {
        internal const int DbfId = 91511;
        internal const string CaseId = "ETC_098t";

        // 首次用时把池子物化成快照（卡表装载完之后才建局）；按 ID 排序让随机取牌对同一卡表稳定。
        private static readonly Lazy<Card[]> Weapons = new Lazy<Card[]>(() => Cards.All
            .Where(p => p.Type == CardType.WEAPON && p.Collectible && p.Implemented)
            .OrderBy(p => p.Id, StringComparer.Ordinal)
            .ToArray());

        internal static Card[] WeaponPool => Weapons.Value;

        [LeagueCard("ETC_098", DbfId, Version = "c2ecb5cc2485")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var opponent = c.Opponent;
                if (opponent == null || opponent.BoardZone.IsFull) return;
                var caseMinion = (Minion)Entity.FromCard(opponent, Cards.FromId(CaseId),
                    new EntityData { { GameTag.DISPLAYED_CREATOR, s.Id } });
                Generic.SummonBlock(g, caseMinion, -1, s);
            }) };
        }

        // 乐器箱（ETC_098t）：0/3，亡语把一张随机武器放进箱子对手的手牌（就是场务玩家的手牌）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b049d529ecb8）。
        [LeagueCard("ETC_098t", 94860, Version = "b049d529ecb8")]
        internal static void ConfigureCase(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.DEATHRATTLE] = 1;   // 卡表行自带（mechanics 里），这里点亮一次不依赖行
            card.Power = new Power { DeathrattleTask = new CustomTask((g, c, s, t, k) => {
                var recipient = c.Opponent;
                if (recipient == null) return;
                Card[] pool = WeaponPool;
                if (pool.Length == 0) return;
                Card pick = pool[g.Random.Next(pool.Length)];
                g.OnRandomHappened(true);
                var weapon = Entity.FromCard(recipient, pick,
                    new EntityData { { GameTag.DISPLAYED_CREATOR, s.Id } });
                HiddenZoneRules.SetProvenance(weapon, new Provenance(ProvenanceKind.RandomCard,
                    0, (int)CardType.WEAPON, (int)CardClass.INVALID));
                Generic.AddHandPhase(recipient, weapon);
            }) };
        }
    }
}
