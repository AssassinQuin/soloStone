using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 漏斗蛋糕（JAM_025）：「为一个随从及其相邻随从恢复 #3 点生命值。每有一个过量治疗，复原一个法力水晶。」
    /// 相邻随从是目标所在一侧的左右两格（引擎的 GetAdjacentMinions，边上就少一个，独一个就没有）。
    /// 「过量治疗」（Overheal 关键词，真实游戏 2023-03 设计师 Leo Robles 的规则）：治疗量超过目标所缺生命的
    /// 就算一次——治完会超过生命上限：满血的（缺 0）和缺 1、2 点的都算，缺 3 点的正好补满不算。
    /// 每一个这样的目标给本回合复原 1 个法力水晶（引擎的临时法力，硬币的同一个办法，可以超过上限）。
    /// </summary>
    internal static class FunnelCake
    {
        internal const int DbfId = 95394;
        private const int HealAmount = 3;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c0aa788aeb1a）。
        [LeagueCard("JAM_025", 95394, Version = "c0aa788aeb1a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                if (!(t is Minion chosen) || chosen.Zone != chosen.Controller.BoardZone) return;
                var targets = new[] { chosen }.Concat(chosen.GetAdjacentMinions()).ToArray();
                int overhealed = targets.Count(target => target.Damage < HealAmount);
                HealingRules.Heal((IPlayable)s, targets, HealAmount);
                if (overhealed > 0) Generic.AddTempMana(c, overhealed);
            }) };
        }
    }
}
