using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 核心版风怒（CORE_CS2_039）：「使一个随从获得风怒。」经典版 CS2_039 的上游脚本原样搬过来
    /// （ComplexTask.WindFury）；核心版是另一张卡（dbf 69515），没有上游脚本。
    /// </summary>
    internal static class LeagueWindfury
    {
        internal const int DbfId = 69515;
        internal const string Id = "CORE_CS2_039";

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.WindFury(EntityType.TARGET) };
        }
    }

    /// <summary>
    /// 核心版石化武器（CORE_CS2_045）：「在本回合中，使一个友方角色获得 +3 攻击力。」
    /// 经典版的上游脚本原样搬过来：挂 CS2_045e（自动附魔，+3 攻、本回合结束消失）。
    /// </summary>
    internal static class LeagueRockbiter
    {
        internal const int DbfId = 69517;
        internal const string Id = "CORE_CS2_045";

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new AddEnchantmentTask("CS2_045e", EntityType.TARGET) };
        }
    }

    /// <summary>
    /// 步移山丘（WW_382）：9 费 4/16，突袭、吸血、超级风怒、过载（2）——除超级风怒外全在卡表标签里，
    /// 引擎自己结；卡表 mechanics 漏了超级风怒（1207），文本里有，这里补上标签
    /// （CombatRules.AttackLimit 按 MEGA_WINDFURY 给 4 次攻击）。
    /// </summary>
    internal static class WalkingMountain
    {
        internal const int DbfId = 101482;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.MEGA_WINDFURY] = 1;
        }
    }
}
