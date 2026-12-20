using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 艾泽里特苦囚（WW_360，dbf 101093）：4 费 2/3 的中立稀有随从，嘲讽。卡表文本「战吼，快枪：召唤一个
    /// 本随从的复制。」
    /// 规则出处（Hearthstone Wiki 的 Azerite Chain Gang 页，2026-12-20 下载原页读过）：卡面「Taunt.
    /// Battlecry and Quickdraw: Summon a copy of this.」；页面没有备注一节，补丁记录只有
    /// 「Patch 28.0.0.189017 (2023-11-07): Added」。
    /// 「战吼，快枪」读成同一段结算：从手里打出就召唤一个复制。快枪（KeywordRules.Quickdraw）本来就是
    /// 「这张牌这一回合进的手牌、并且从手里打出」，而战吼只在从手里打出时发生——两条同时成立时也只召一个
    /// 复制，所以「战吼」这一条已经覆盖每一次从手里打出的情形，效果不需要按快枪再判一次；快枪标签（2905）
    /// 在卡表行里，快枪池（如 WW_411 的发现池）按它认这张牌。复制走 SummonCopyTask（SOURCE）：照抄场上
    /// 随从当时的属性，战场满时任务自己 STOP（引擎的让位规矩）；召唤不是打出，复制的复制不再触发战吼。
    /// 嘲讽标签（190）在卡表行里，引擎自己处理。
    /// </summary>
    internal static class AzeriteChainGang
    {
        internal const int DbfId = 101093;

        [LeagueCard("WW_360", DbfId, Version = "a2acad15a09b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
        }
    }
}
