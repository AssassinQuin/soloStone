// 破损的麦克风（ETC_078t）单卡行为文件：装备中的武器使其英雄受到的所有伤害加 1（0 点伤害不加）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 94858）；本体 MC布林顿（ETC_078）的战吼把它装备给对手。
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>破损的麦克风（ETC_078t）：1 费 1/2 武器，装备着的英雄受到的所有伤害加 1。</summary>
    internal static class BrokenMicrophone
    {
        [LeagueCard("ETC_078t", 94858, Version = "420c052efc95")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // PREDAMAGE 触发器写在武器自己的 Power.Trigger 上（伤害加 1 照虚触侍从 SW_446 的写法）：
            // WeaponTask 装备时激活、Hero.ClearWeapon 摘除——麦克风在装备着才加伤害，换掉/砍坏即失效。
            card.Power = new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.HERO,
                Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                FastExecution = true,
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    g.CurrentEventData.EventNumber = DamageArithmetic.Add(g.CurrentEventData.EventNumber, 1);
                })
            } };
        }
    }
}
