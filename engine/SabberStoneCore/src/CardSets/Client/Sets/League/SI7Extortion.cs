using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 军情七处的要挟（SW_412）：「可交易。对一个未受伤的角色造成 $3 点伤害。」
    /// 可交易是引擎自带的机制（看卡牌数据里的标签）。目标必须是未受伤的角色（REQ_UNDAMAGED_TARGET）；
    /// $3：吃法术强度（DamageTask 的 spellDmg）。
    /// </summary>
    internal static class SI7Extortion
    {
        internal const int DbfId = 64033;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bd106dee82f8）。
        [LeagueCard("SW_412", 64033, Version = "bd106dee82f8")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_UNDAMAGED_TARGET, 0 } });
            card.Power = new Power { PowerTask = new DamageTask(3, EntityType.TARGET, true) };
        }
    }
}
