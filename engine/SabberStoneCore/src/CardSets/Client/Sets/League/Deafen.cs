using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 致聋术（JAM_022）：「沉默一个随从。连击：并对其造成 $2 点伤害。」
    /// 引擎里连击激活时跑的是 ComboTask 而不是 PowerTask，所以连击的那一份要把沉默也写上：先沉默、再造成 2 点伤害
    /// （法术伤害，吃法强）。圣盾在沉默那一步就去掉了，吃不到后面的伤害。
    /// </summary>
    internal static class Deafen
    {
        internal const int DbfId = 98377;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 afd11d4551ff）。
        [LeagueCard("JAM_022", 98377, Version = "afd11d4551ff")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = new SilenceTask(EntityType.TARGET),
                ComboTask = ComplexTask.Create(
                    new SilenceTask(EntityType.TARGET),
                    new DamageTask(2, EntityType.TARGET, true))
            };
        }
    }
}
