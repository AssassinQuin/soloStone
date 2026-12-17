using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 阿肯尼特的启示（GDB_852，dbf 110893）：1 费奥术学派的德鲁伊普通法术。卡表文本「抽一张牌。如果该牌是法术牌，
    /// 则其法力值消耗减少（1）点。」
    /// 规则出处（Hearthstone Wiki 的 Arkonite Revelation 页，2026-12-15 下载原页读过）：卡面「Draw a card. If it's a
    /// spell, it costs (1) less.」；补丁记录只有一行「Patch 31.0.0.210009 (2024-10-29): Added.」，此后没有改动；页面
    /// 没有备注一节。
    /// 抽牌走 EffectContext.DrawEntity（暗语预知 ElderWordForesight 的同款写法）：满手烧牌时它返回空，烧掉的那张不进
    /// 手牌也就不减费；牌库空了照引擎的抽牌走疲劳。减费只落在抽到的那一张上（只此一张）：法术就当场挂一次减 1 的
    /// 附魔（Shadewing 的写法：new Enchant(...).ActivateTo，卡表里没有这张卡的附魔行，直接用带效果的附魔不走卡牌）；
    /// 抽到随从、武器就不动。
    /// </summary>
    internal static class ArkoniteRevelation
    {
        internal const int DbfId = 110893;

        [LeagueCard("GDB_852", DbfId, Version = "007c3952e980")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                var drawn = ctx.DrawEntity();
                // 满手烧牌返回空；抽到的牌要还在手牌里才减费（抽到即施放的牌当场离手的路径，这里查一遍区域挡住）。
                if (drawn != null && drawn.Zone?.Type == Zone.HAND && drawn.Card.Type == CardType.SPELL)
                    new Enchant(Effects.ReduceCost(1)).ActivateTo(drawn);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
