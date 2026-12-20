using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 原野联络人（BAR_317）：「在你使用一张战吼牌或连击牌后，抽一张牌。」
    /// 触发器在场上，本家打出一张牌之后看那张牌：带战吼或连击标签的才抽一张（法术、随从、武器都算）。
    /// </summary>
    internal static class FieldContact
    {
        internal const int DbfId = 62888;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c804eb63c13f）。
        [LeagueCard("BAR_317", 62888, Version = "c804eb63c13f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(played => played.Card[GameTag.BATTLECRY] != 0 || played.Card[GameTag.COMBO] != 0),
                SingleTask = new DrawTask(1)
            } };
        }
    }
}
