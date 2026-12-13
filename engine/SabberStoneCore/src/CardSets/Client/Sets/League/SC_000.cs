using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 孵化池（SC_000，dbf 112799）：1 费的场所，耐久 2，多职业普通（MULTIPLE_CLASSES 8453），异虫。卡表文本「获取一张1/1的跳虫。亡语：在本回合中，你的异虫随从具有突袭。」
    /// 规则出处（Hearthstone Wiki 的 Spawning Pool 页，2026-12-13 下载原页读过）：卡面「[x]Get a 1/1 Zergling. Deathrattle: Your Zerg
    /// minions have Rush this turn.」；页面的完整标签是「ZERG=1 COST=1 HEALTH=2 COLLECTIBLE=1 RARITY=1 CARDTYPE=39 DEATHRATTLE=1 MINI_SET=1
    /// 1724=1 RUSH=1 MULTIPLE_CLASSES=8453」，耐久一栏是 2，没有冷却；版本是补丁记录的最后一条「Patch 35.0.0.237510 (2026-03-10):
    /// Now costs 1 (Down from 2).」。备注一节：「The effect of the location is to add a Zergling to the player's hand. When the location
    /// loses all of its durability, the Deathrattle is triggered.」
    /// 启动：往手牌里加一张跳虫（SC_010），不再冷却。耐久用完时的亡语给自己挂 SC_000te：它的光环落在自己场上的异虫随从上，给突袭；
    /// 卡表的行里带一回合效果的标签（362），回合结束引擎统一撤。
    /// </summary>
    internal static class SpawningPool
    {
        internal const string Rush = "SC_000te";

        [LeagueCard("SC_000", 112799, Version = "3737ad88146b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            // 卡页的标签表里有 DEATHRATTLE=1，卡表的行里不带，在这里补。
            card.Tags[GameTag.DEATHRATTLE] = 1;
            card.Power = new Power {
                LocationActivation = new LocationActivation { Task = new AddCardTo("SC_010", EntityType.HAND) },
                DeathrattleTask = new AddEnchantmentTask(Rush, EntityType.CONTROLLER)
            };
        }

        // 虫族速推（SC_000te，dbf 112803，孵化池的附魔）：卡表文本「Your Zerg minions have Rush this turn.」
        [LeagueCard("SC_000te", 112803, Version = "b99216b276a9")]
        internal static void ConfigureRush(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD, new Effect(GameTag.RUSH, EffectOperator.SET, 1)) {
                Condition = new SelfCondition(p => FamilyRules.Is(p, CardFamily.Zerg)) } };
        }
    }
}
