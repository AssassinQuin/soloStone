using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灰贤鹦鹉（DED_515，dbf 65682）：6 费随从。「战吼：重复你施放的上一个法力值消耗大于或等于
    /// （6）点的法术。」从对局历史事实的施放记录里找本玩家亲手施放、结算完成、原费用 (6) 以上的
    /// 最后一个法术，作为效果施放重放一遍（原目标记录里没有，照文本的「尽可能以敌人为目标」
    /// 用敌方角色做候选，挑不到合法目标时改在全部合法目标里挑——这是近似，见 proof）。没施放过就没得重复。
    /// </summary>
    internal static class GreySageParrot
    {
        internal const int DbfId = 65682;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f624baec6572）。
        [LeagueCard("DED_515", 65682, Version = "f624baec6572")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var last = LeagueMageCasts.PlayerCasts(c)
                    .LastOrDefault(f => f.Definition.ReadDefinition().Cost >= 6);
                if (last == null) return;
                LeagueMageCasts.Cast(g, c, s, last.Definition.ReadDefinition(), LeagueMageCasts.EnemyCandidates(c));
            }) };
        }
    }
}
