using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 被禁锢的安塔恩（TOY_400t4，dbf 102327）：5 费 10/6 的恶魔，休眠 2 回合；醒来时 10 点伤害随机
    /// 分给所有敌人。初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Imprisoned Antaen 页，2026-12-19 下载原页读过）：卡面
    /// 「&lt;b&gt;Dormant&lt;/b&gt; for 2 turns. When this awakens, deal 10 damage randomly split among all enemies.」；
    /// 补丁记录「Patch 17.0.0.44222 (2020-03-26): Added.」（5 费）、「Patch 17.0.0.45310 (2020-04-09):
    /// Now costs 6 (Up from 5).」、「Patch 23.0.0.135540 (2022-04-05): Now costs 5 (Down from 6).」——
    /// 数值（5 费 10/6）与文本和现代印制版 BT_934 完全相同，这张初版印刷上两者没有差别。
    /// 休眠用引擎现成的 DormantDefinition（2 回合、无唤醒条件；野性灵种 REV_360t 一线同一条路，
    /// 登记时 DormantRules.Validate 核对）；唤醒的 10 点伤害挂在 onAwaken 上：10 发各 1 点随机打向
    /// 全部敌方角色（ComplexTask.Repeat + ComplexTask.DamageRandomTargets，CORE_BT_493 愤怒的女祭司
    /// 同一条路；「随机分给所有敌人」就是这个逐发随机的口径，一个空场时全落在敌方英雄身上）。
    /// </summary>
    internal static class ImprisonedAntaen
    {
        internal const int DbfId = 102327;

        [LeagueCard("TOY_400t4", DbfId, Version = "7adcc6aa361d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Dormant = new DormantDefinition(2, null,
                onAwaken: ComplexTask.Repeat(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), 10));
        }
    }
}
