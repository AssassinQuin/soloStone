using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 纳迦侍从（TID_098）：「在你对本随从施放一个法术后，抽一张牌。」
    /// 触发挂在 AFTER_CAST 上，来源限定「本方施放、目标正是自己的法术」（FRIENDLY_SPELL_CASTED_ON_THE_OWNER），
    /// 所以法术结算完才抽；指定别的随从、不指定目标、对手施放的法术都不触发。
    /// </summary>
    internal static class Myrmidon
    {
        internal const int DbfId = 73427;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b812c93f2917）。
        [LeagueCard("TID_098", 73427, Version = "b812c93f2917")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) {
                    TriggerSource = TriggerSource.FRIENDLY_SPELL_CASTED_ON_THE_OWNER,
                    SingleTask = new DrawTask(1)
                }
            };
        }
    }
}
