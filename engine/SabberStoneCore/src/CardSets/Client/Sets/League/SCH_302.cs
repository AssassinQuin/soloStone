using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 流光之赐（SCH_302）：「使一个随从获得圣盾，并召唤一个1/1的复制。」
    /// 目标可以是任意一方的随从（REQ_MINION_TARGET）。先给圣盾，再召唤它的一份复制并把复制改成 1/1：
    /// 复制在圣盾之后做，所以带着刚获得的圣盾（SummonCopyTask 照抄场上的随从）。
    /// 复制召唤在施法者这一边；战场满了就没有复制，圣盾照给。
    /// </summary>
    internal static class GiftOfLuminance
    {
        internal const int DbfId = 58791;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ce9b2f201fc7）。
        [LeagueCard("SCH_302", 58791, Version = "ce9b2f201fc7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    ComplexTask.DivineShield(EntityType.TARGET),
                    new SummonCopyTask(EntityType.TARGET, addToStack: true),
                    new ApplyEffectTask(EntityType.STACK, Effects.SetAttack(1), Effects.SetMaxHealth(1)))
            };
        }
    }
}
