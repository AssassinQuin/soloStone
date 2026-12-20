using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 日蚀（DMF_058）：「在本回合中，你施放的下一个法术将施放两次。」
    /// 走引擎自己的“再施放一次”机制：RepeatRules.Grant 给控制者挂一层充能（附魔 DMF_058e），
    /// 本回合从手里打出的下一个法术被记上“还要再放一次”，结算完再照原目标放一遍（DecisionSpell.FinishDecisionCast）。
    /// 充能的附魔带“本回合”标签（卡表里的 TAG_ONE_TURN_EFFECT），回合结束时随一回合效果一起清掉；
    /// 没打出去也就不再留着。写法同 EMERALD_DREAM 的月神引力（EDR_464e2）。
    /// </summary>
    internal static class SolarEclipse
    {
        internal const int DbfId = 61450;
        internal const int ChargeDbfId = 61458;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c5abece60458）。
        [LeagueCard("DMF_058", 61450, Version = "c5abece60458")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => RepeatRules.Grant(c, (IPlayable)s, "DMF_058e"))
            };
        }

        // 充能的载体：没有效果，只带着“本回合”标签和计数的脚本位。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 100cab574a02）。
        [LeagueCard("DMF_058e", 61458, Version = "100cab574a02")]
        internal static void ConfigureCharge(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
