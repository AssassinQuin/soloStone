using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 针岩图腾（DEEP_008，dbf 102172）：2 费 0/2 的图腾随从（深岩之下迷你系列，萨满/战士双职业——行里
    /// CARDRACE 21 = 图腾；触发特效标签 32 = TRIGGER_VISUAL，不是嘲讽）。
    /// 卡表文本「在你的回合结束时，获得2点护甲值并抽一张牌。」
    /// 规则出处（Hearthstone Wiki 的 Needlerock Totem 页，2026-12-20 下载原页读过）：卡面「At the end of your
    /// turn, gain 2 Armor and draw a card.」；页面没有备注一节，改动记录只有 28.4 添加卡牌与 31.4 拆双职业组。
    /// 回合结束触发（只算自己这回合：TURN_END，TriggerSource.FRIENDLY，CostumedSinger 同一条路）：
    /// 给控制者的英雄 +2 护甲（ArmorTask），抽一张牌（DrawTask——手满时烧掉，是引擎抽牌的统一口径）。
    /// </summary>
    internal static class NeedlerockTotem
    {
        internal const int DbfId = 102172;

        [LeagueCard("DEEP_008", DbfId, Version = "93415f37170c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = ComplexTask.Create(new ArmorTask(2), new DrawTask(1))
            } };
        }
    }
}
