using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 护盾充能器（SC_759，dbf 113178）：2 费的法师普通法术，星灵。卡表文本「获得6点护甲值。你的下一张星灵法术牌的法力值消耗减少（2）点。」
    /// 规则出处（Hearthstone Wiki 的 Shield Battery 页，2026-12-13 下载原页读过）：卡面「Gain 6 Armor. Your next Protoss spell
    /// costs (2) less.」；页面的完整标签是「CLASS=4 COLLECTIBLE=1 RARITY=1 CARDTYPE=5 COST=2 PROTOSS=1 MINI_SET=1 1724=1」；补丁记录
    /// 只有一行「Patch 31.4.0.214839 (2025-01-21): Added.」。页面没有备注一节。
    /// 效果是先获得护甲，再给自己挂附魔 SC_759e：手牌光环，只落在星灵法术上；自己打出星灵法术的那一刻撤掉（写法同血帆桨手
    /// CS3_008e，只减一张）。没有写「本回合」，打出星灵法术之前它一直在，跨回合。
    /// </summary>
    internal static class ShieldBattery
    {
        internal const string Enchant = "SC_759e";

        [LeagueCard("SC_759", 113178, Version = "70ee6e9e0be7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Protoss);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new ArmorTask(6).Process(g, c, s, t, k);
                new AddEnchantmentTask(Enchant, EntityType.CONTROLLER).Process(g, c, s, null, k);
            }) };
        }

        // 卡莱智慧（SC_759e，dbf 118216，护盾充能器的附魔）：卡表文本「Your next Protoss spell costs (2) less.」
        [LeagueCard("SC_759e", 118216, Version = "28e39a44dbe4")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Aura = FamilyRules.CostLess(CardFamily.Protoss, 2, CardType.SPELL, AuraType.HAND),
                Trigger = FamilyRules.RemovedWhenPlayed(CardFamily.Protoss, CardType.SPELL)
            };
        }
    }
}
