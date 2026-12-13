using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 跳虫（SC_010，dbf 112867）：1 费 1/1 的多职业稀有随从（MULTIPLE_CLASSES 8453），星际争霸迷你系列，阵营 Zerg（牌族，E21：在这里申报）。卡表文本「战吼：召唤一个1/1的跳虫。」
    /// 规则出处（Hearthstone Wiki 的 Zergling 页，2026-12-13 下载原页读过）：卡面「Battlecry: Summon a 1/1 Zergling.」，页面标着
    /// 「Faction: Zerg」；补丁记录里和效果有关的两条，后一条是最新版本：「Patch 31.4.0.214839 (2025-01-21): Added.」
    /// 「Patch 32.0.0.217964 (2025-03-18): Now reads: "Battlecry: Summon a 1/1 Zergling." (previously: "Battlecry: Summon a copy of this.")」。
    /// 页面没有备注一节。
    /// 卡表里没有单独的跳虫衍生牌（没有 SC_010t），召唤的就是 SC_010 这张卡，召唤进场不触发战吼；战场满了召唤任务自己让位（SummonTask）。
    /// </summary>
    internal static class Zergling
    {
        [LeagueCard("SC_010", 112867, Version = "71cce117ab6b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { PowerTask = new SummonTask("SC_010") };
        }
    }
}
