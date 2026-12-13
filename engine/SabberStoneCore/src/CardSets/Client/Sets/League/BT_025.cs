using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 智慧圣契（BT_025，dbf 56555）：2 费圣骑士稀有法术，神圣学派。卡表文本「使一个随从获得+1/+1，以及“亡语：将一张‘智慧圣契’置入你的手牌”。」
    /// 规则出处（Hearthstone Wiki 的 Libram of Wisdom 页，2026-12-13 下载原页读过）：卡面「Give a minion +1/+1 and "Deathrattle: Add a
    /// 'Libram of Wisdom' spell to your hand."」；页面的完整标签是「CLASS=5 RARITY=3 COST=2 CARDTYPE=5 COLLECTIBLE=1 1546=1 DEATHRATTLE=1」；
    /// 版本是补丁记录的最后一条「Patch 20.0.0.77662 (2021-03-25): Spell school is now Holy (previously: no spell school).」。页面没有备注一节。
    /// 效果是把附魔圣光的智慧（BT_025e）挂到目标随从上：附魔带 +1/+1，还带一个亡语任务，往手牌里加一张智慧圣契（卡表里没有单独的衍生法术，
    /// 加的就是这张卡本身）。被附魔的随从死亡时，引擎自己把附魔的亡语排进队列（Model/Entities/Enchantment）。
    /// 读法：「你的手牌」是被附魔的随从的操控者的手牌——引擎里附魔的亡语以那个随从的操控者为控制者；页面没有写打在敌方随从上的情况。
    /// </summary>
    internal static class LibramOfWisdom
    {
        internal const string Enchant = "BT_025e";

        [LeagueCard("BT_025", 56555, Version = "43d2b72abf4c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Libram);     // 圣契：标签 1546，卡表的行里不带，在这里申报（E21）
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new AddEnchantmentTask(Enchant, EntityType.TARGET) };
        }

        // 圣光的智慧（BT_025e，dbf 57472）：「+1/+1。亡语：将一张‘智慧圣契’置入你的手牌。」只作为智慧圣契的附魔出现。
        [LeagueCard("BT_025e", 57472, Version = "abe7fc8f7e72")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)),
                DeathrattleTask = new AddCardTo("BT_025", EntityType.HAND)
            };
        }
    }
}
