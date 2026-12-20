using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 暗影布缝针（SW_012，0/3 武器）：「在你施放一个暗影法术后，对所有敌人造成 1 点伤害。失去 1 点耐久度。」
    /// 触发挂在武器上，装备时激活、武器离开时移除（写法和上游同文的 KAR_097t 一样）：
    /// 自己施放的法术派系是暗影才触发；这 1 点来自武器不是法术，不吃法强（文本里也没有 $）；耐久掉到 0 武器销毁。
    /// </summary>
    internal static class ShadowclothNeedle
    {
        internal const int DbfId = 63732;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d283b1fc4d9d）。
        [LeagueCard("SW_012", 63732, Version = "d283b1fc4d9d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(LeagueSpellSchool.IsShadow),
                    SingleTask = ComplexTask.Create(
                        new DamageTask(1, EntityType.ENEMIES),
                        new DamageWeaponTask(false))
                }
            };
        }
    }
}
