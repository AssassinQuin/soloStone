using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 笨拙的杂役（WORK_040，dbf 110853）：3 费 2/5。
    /// 「在任意卡牌被抽到后，将其变为临时卡牌。」不分敌我：抽牌触发的来源是抽到的那张牌
    /// （TriggerSource.ALL），抽到的牌还在抽牌方手牌里（手牌满烧掉的不算）时，
    /// 用引擎的正式临时牌机制（TemporaryRules.Make）把它标成临时牌——打出后销毁，
    /// 辅助附魔 Temporary（GBL_999e）由引擎自己挂。
    /// </summary>
    internal static class ClumsySteward
    {
        internal const int DbfId = 110853;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 99f9f7bfca6a）。
        [LeagueCard("WORK_040", 110853, Version = "99f9f7bfca6a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.DRAW) {
                    TriggerSource = TriggerSource.ALL,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (t == null || t.Zone != t.Controller.HandZone) return;
                        TemporaryRules.Make(t);
                    })
                }
            };
        }
    }
}
