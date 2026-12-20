using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鬼魅攻击（RLK_573）：「造成 $1 点伤害。连击：抽一张牌。」
    /// $1：吃法术强度（DamageTask 的 spellDmg）。目标任意角色。连击任务代替普通任务，所以连击的那一份是「伤害、抽牌」两步。
    /// </summary>
    internal static class GhostlyStrike
    {
        internal const int DbfId = 86209;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8648f7ee51bb）。
        [LeagueCard("RLK_573", 86209, Version = "8648f7ee51bb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power {
                PowerTask = new DamageTask(1, EntityType.TARGET, true),
                ComboTask = StateTaskList.Chain(new DamageTask(1, EntityType.TARGET, true), new DrawTask(1))
            };
        }
    }
}
