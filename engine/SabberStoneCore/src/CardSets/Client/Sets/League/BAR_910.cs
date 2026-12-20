using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 牺牲魔典（BAR_910，dbf 63191）：「消灭一个友方随从。对所有敌方随从造成 $2 点伤害。」
    /// 目标只能是友方随从；先消灭祭品，再对全部敌方随从造成 2 点伤害（吃法强）。
    /// </summary>
    internal static class GrimoireOfSacrifice
    {
        internal const int DbfId = 63191;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 da10220d3ab7）。
        [LeagueCard("BAR_910", 63191, Version = "da10220d3ab7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DestroyTask(EntityType.TARGET),
                new DamageTask(2, EntityType.OP_MINIONS, true)) };
        }
    }
}
