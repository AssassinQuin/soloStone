using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 建造水晶塔（SC_755，dbf 113173）：0 费的德鲁伊普通法术，星灵。卡表文本「在本回合中，你的下一张星灵牌的法力值消耗减少（2）点。」
    /// 规则出处（Hearthstone Wiki 的 Construct Pylons 页，2026-12-13 下载原页读过）：卡面「Your next Protoss card this turn costs
    /// (2) less.」；页面的完整标签是「CLASS=2 COLLECTIBLE=1 RARITY=1 CARDTYPE=5 PROTOSS=1 MINI_SET=1 1724=1」；补丁记录只有一行
    /// 「Patch 31.4.0.214839 (2025-01-21): Added.」。页面没有备注一节。
    /// 效果是给自己挂附魔 SC_755e2：手牌光环，只落在星灵牌上；自己打出星灵牌的那一刻撤掉（写法同血帆桨手 CS3_008e，只减一张）。
    /// 「本回合」靠一回合效果的标签（362）：回合结束引擎统一撤。卡表的行里 SC_000te 带这个标签，SC_755e2 的行里没有，在下面补上。
    /// </summary>
    internal static class ConstructPylons
    {
        internal const string Enchant = "SC_755e2";

        [LeagueCard("SC_755", 113173, Version = "5d899210830a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Protoss);
            card.Power = new Power { PowerTask = new AddEnchantmentTask(Enchant, EntityType.CONTROLLER) };
        }

        // 灵能矩阵（SC_755e2，dbf 118197，建造水晶塔的附魔）：卡表文本「Your next Protoss card this turn costs (2) less.」
        [LeagueCard("SC_755e2", 118197, Version = "5f43b341bc18")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Aura = FamilyRules.CostLess(CardFamily.Protoss, 2, null, AuraType.HAND),
                Trigger = FamilyRules.RemovedWhenPlayed(CardFamily.Protoss)
            };
        }
    }
}
