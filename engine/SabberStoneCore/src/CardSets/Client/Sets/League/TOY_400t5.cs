using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 愤怒的女祭司（TOY_400t5，dbf 102330）：7 费 6/7 的恶魔，回合结束时 6 点伤害随机分给所有敌人。
    /// 初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Priestess of Fury 页，2026-12-19 下载原页读过）：卡面
    /// 「At the end of your turn, deal 6 damage randomly split among all enemies.」；补丁记录
    /// 「Patch 17.0.0.44222 (2020-03-26): Added.」（上线 6/7）、「Patch 17.2.1.48313 (2020-05-18):
    /// Now has 5 health (Down from 7).」、「Patch 23.0.0.135540 (2022-04-05): Now has 7 health (Up from 5).」
    /// ——7 点生命是初版值（也是现行值），现代印制版 BT_493 / CORE_BT_493 与这张初版在数值和文本上
    /// 完全相同。
    /// 行为照现代兄弟 CORE_BT_493（Sets/CORE/DemonHunter/PriestessOfFury.cs）原样：自己的回合结束
    /// （TURN_END，不带 EitherTurn 只在自己的回合发）6 发各 1 点随机打向全部敌方角色
    /// （ComplexTask.Repeat + ComplexTask.DamageRandomTargets；触发里把每一发打完，死亡清理交给外层阶段）。
    /// </summary>
    internal static class PriestessOfFury
    {
        internal const int DbfId = 102330;

        [LeagueCard("TOY_400t5", DbfId, Version = "1d50f6680b53")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    // Finish all missiles in this trigger; death cleanup belongs to the enclosing phase.
                    SingleTask = ComplexTask.Repeat(ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 1), 6)
                }
            };
        }
    }
}
