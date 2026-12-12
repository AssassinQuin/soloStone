using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奇利亚斯豪华版3000型（TOY_330，dbf 102983）：可收集的卡本身是 0 费 0/0 机械，构筑时选两个模块。
    /// 规则（Hearthstone Wiki 的 Zilliax Deluxe 3000，2026-12-12 查）：必须正好选两个模块；两个模块的攻击力、生命值、费用和
    /// 全部卡面文字合成一张牌；外观件（TOY_330t5…t12）纯粹是外观，不影响对局；不进随机和发现池；不能放进乐队经理的乐队。
    /// 合成在开局建牌库时做（Actions/DeckbuildingRules 的 StartingCard → GeneratedDefinitionRules.Deluxe，和僵尸野兽是同一个合成器）：
    /// 牌库里的这张牌一开始就是合成后的样子——费用、属性值是两个模块的和，关键词取并集，战吼、亡语、触发、光环按模块拼起来，
    /// 模块编号记在标签 471、472 上。所以模块自己各写各的行为，合成去读它们；这里的 Configure 只把可收集的卡标成有行为。
    /// </summary>
    internal static class ZilliaxDeluxe3000
    {
        internal const string DoubledAttack = "TOY_330t94e";

        [LeagueCard("TOY_330", 102983, Version = "32a3900df48f")]
        internal static void Configure(Card card)
        {
            // 对局里它只会以合成后的样子出现（没有模块的牌表，引擎不开局）；不进老随机池。
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // 递归模块（TOY_330t92）：1 费 1/1。「亡语：将本牌洗入你的牌库。」洗进去的是本随从现在这张牌：亡语由合成后的
        // 随从执行，来源是它，所以带模块的版本回到牌库；洗的是新的一张（卡面的数值，不带身上的附魔和伤）。
        [LeagueCard("TOY_330t92", 104944, Version = "cfbb4445e23a")]
        internal static void ConfigureRecursive(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((g, c, s, t, k) => Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, s.Card)))
            };
        }

        // 失控模块（TOY_330t93）：2 费 4/4。「在你的回合结束时，对你的英雄造成 3 点伤害。」回合结束触发不带 EitherTurn，
        // 只在它主人的回合结束时点亮（同达克汗·德拉希尔）。
        [LeagueCard("TOY_330t93", 104945, Version = "1664f1cc3f31")]
        internal static void ConfigureHaywire(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g, c, s, t, k) => new EffectContext(g, c.Id, s.Id).Damage(c.Hero.Id, 3))
            } };
        }

        // 能量模块（TOY_330t94）：2 费 1/3。「在你的回合开始时，使本随从的攻击力翻倍。」
        [LeagueCard("TOY_330t94", 104946, Version = "1a3824fb4064")]
        internal static void ConfigurePower(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                SingleTask = new CustomTask((g, c, s, t, k) =>
                    new EffectContext(g, c.Id, s.Id).GiveBuff(s.Id, DoubledAttack))
            } };
        }

        // 能量模块的附魔（TOY_330t94e）：攻击力翻倍。挂在随从身上，沉默一起去掉。翻倍要用引擎带类型的攻击力效果
        // （ATK.Effect，写法同上游的 AzsharasTriumph）：普通 Effect 直接写标签，随从的攻击力不读它。
        [LeagueCard("TOY_330t94e", 104952, Version = "6b009ef3c3c9")]
        internal static void ConfigureDoubled(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, 2)) };
        }

        // 输能模块（TOY_330t95）：3 费 2/2。「你的其他随从具有+1攻击力。」光环覆盖本方战场、自己除外。
        [LeagueCard("TOY_330t95", 104947, Version = "a4e27a5368e7")]
        internal static void ConfigurePylon(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, Effects.Attack_N(1)) };
        }

        // 病毒模块（TOY_330t96）：4 费 2/5。「无法被法术和英雄技能锁定，剧毒。」两个关键词都来自定义标签。
        [LeagueCard("TOY_330t96", 104948, Version = "fc0bfba7cbaf")]
        internal static void ConfigureVirus(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // 复制模块（TOY_330t97）：4 费 3/3。「战吼：召唤一个本随从的复制。」复制的是合成后的随从（数值、关键词一起复制）。
        [LeagueCard("TOY_330t97", 104949, Version = "c004e6b6bd0e")]
        internal static void ConfigureTwin(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
        }

        // 计数模块（TOY_330t98）：4 费 1/3。「你每有一个随从，本牌的法力值消耗便减少（1）点。」走引擎的动态费用光环
        // （同血肉巨人），只数自己场上能被效果看到的随从。
        [LeagueCard("TOY_330t98", 104950, Version = "153a5b668b2e")]
        internal static void ConfigureTicking(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.CountInteractable()) };
        }

        // 完美模块（TOY_330t99）：5 费 3/2。圣盾、嘲讽、吸血、突袭，都来自定义标签。
        [LeagueCard("TOY_330t99", 104951, Version = "cf17c03f6f86")]
        internal static void ConfigurePerfect(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
