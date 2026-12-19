using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 能量灌注（EX1_194，dbf 60067）：4 费牧师免费法术，神圣学派（传承系列）。卡表文本「使一个随从获得+2/+6。」
    /// 规则出处（Hearthstone Wiki 的 Power Infusion 页，2026-12-19 下载原页读过）：卡面「Give a minion +2/+6.」；
    /// 补丁记录最后三条「Patch 20.0.0.77662 (2021-03-25): Spell school is now Holy (previously: no spell school).
    /// Card moved from Classic set to Legacy set.」「Patch 17.2.0.47374 (2020-05-12): Rarity changed to Free
    /// (previously Common).」「Patch 17.0.0.44222 (2020-03-26): Added.」；页面没有备注一节，wiki 标签有 Targeted。
    /// 现行文本没有嘲讽（重印后的传承版把旧版「+2/+6 and Taunt」的嘲讽去掉了，以卡表和现行卡面为准）。
    /// 「一个随从」不限己方（上游「Give a minion +4/+4」的祝福之王 CS2_092 出牌要求只有 REQ_TARGET_TO_PLAY 加
    /// REQ_MINION_TARGET），打在敌方随从上也可以。+2/+6 是卡表里的附魔 EX1_194e，沉默可去。
    /// </summary>
    internal static class PowerInfusion
    {
        internal const int DbfId = 60067;

        [LeagueCard("EX1_194", DbfId, Version = "6a38e81337bb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = new AddEnchantmentTask("EX1_194e", EntityType.TARGET) };
        }

        // 能量灌注（EX1_194e，dbf 61897）：卡表文本「+2/+6。」能量灌注的附魔，沉默可去。
        [LeagueCard("EX1_194e", 61897, Version = "7f8fc0bcc613")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(6)) };
        }
    }
}
