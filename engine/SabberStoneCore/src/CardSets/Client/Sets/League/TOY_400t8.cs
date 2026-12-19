using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 眼棱（TOY_400t8，dbf 102335）：3 费法术「&lt;b&gt;Lifesteal&lt;/b&gt;. Deal $3 damage to a minion.
    /// &lt;b&gt;Outcast:&lt;/b&gt; This costs (0).」——流放时 0 费是初版，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Eye Beam 页，2026-12-19 下载原页读过）：补丁记录
    /// 「Patch 17.0.0.45310 (2020-04-09): Now reads: 'Lifesteal. Deal 3 damage to a minion. Outcast:
    /// This costs (1).' (previously: ... This costs (0).)」——3 点伤害和 3 费都没动过，初版和现行的差别
    /// 只有流放价：这张初版印刷是 (0)，现代印制版 BT_801 / CORE_BT_801 是 (1)。
    /// 行为照现代兄弟 CORE_BT_801（Sets/CORE/DemonHunter/EyeBeam.cs）原样，只把 SET 的数从 1 换成 0：
    /// 目标只能是随从（REQ_TARGET_TO_PLAY + REQ_MINION_TARGET）；在手牌最左或最右（流放位，
    /// CostRules.HandCountForCost 同一条口径）时费用 SET 0（AdaptiveCostEffect，跟着手牌变化动态走，
    /// 离开两端费用就回 3）；3 点伤害走 DamageTask 的法术伤害通道（$3 吃法术伤害）；
    /// 吸血在定义行 685 号标签里，伤害结算自己回血。
    /// wiki Notes「The Outcast overrides other cost reduction effects.」——SET 算子覆盖别的减费，
    /// AdaptiveCostEffect 的 SET 语义顺带成立。
    /// </summary>
    internal static class EyeBeam
    {
        internal const int DbfId = 102335;

        [LeagueCard("TOY_400t8", DbfId, Version = "41db9910e866")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power
            {
                Aura = new AdaptiveCostEffect(p => 0, EffectOperator.SET, new SelfCondition(p =>
                    p.Zone == p.Controller.HandZone && (p.ZonePosition == 0 ||
                        p.ZonePosition == SabberStoneCore.Actions.CostRules.HandCountForCost(p) - 1))),
                PowerTask = new DamageTask(3, EntityType.TARGET, true)
            };
        }
    }
}
