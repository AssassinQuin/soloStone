using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 玛瑟里顿（未发售版）（TOY_647，dbf 104521）：8 费 12/12 恶魔猎手传说随从。卡表文本
    /// 「休眠2回合。休眠状态下，在你的回合结束时，对所有敌人造成3点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Magtheridon, Unreleased 页，2026-12-25 读过原页 wikitext）：页面无 Rulings，
    /// hidden 标签「Triggered effect - at the end of your turn」确认伤害是休眠期间的回合结束触发。
    /// 休眠用引擎现成的 DormantDefinition（2 回合、无唤醒条件、挂着 TOY_647e3 做休眠监听；
    /// 被禁锢的安塔恩 TOY_400t4 一线同一条路，登记时 DormantRules.Validate 核对 TOY_647e3 是随魔附魔）。
    /// 休眠的伤害挂在 TOY_647e3 的 TURN_END 触发上（石化食人魔 TLC_253e1 的休眠监听同一条路）：
    /// 附魔随 Make 建立并激活触发，本体醒来的 RemoveHelpers 把它连触发一起摘掉。打 3 给「所有敌人」
    /// 按持有者算（EntityType.ENEMIES），只在自己的回合结束发（石化食人魔守卫同款：parent 还睡着、
    /// 还在场上、轮到持有者）。
    /// </summary>
    internal static class MagtheridonUnreleased
    {
        [LeagueCard("TOY_647", 104521, Version = "6b97f24b7cb7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Dormant = new DormantDefinition(2, null, "TOY_647e3");
        }

        [LeagueCard("TOY_647e3", 104969, Version = "55646239b953")]
        internal static void ConfigureOvertime(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (source is not Enchantment helper || helper.Target is not Minion parent
                        || parent.IsSilenced || !parent.IsDormant || parent.Controller != controller
                        || game.CurrentPlayer != controller
                        || parent.Zone != controller.BoardZone
                        || parent.AppliedEnchantments?.Contains(helper) != true) return;
                    new DamageTask(3, EntityType.ENEMIES).Process(game, controller, source, target, stack);
                })
            } };
        }
    }
}
