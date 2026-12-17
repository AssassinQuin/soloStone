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
    /// 石英碎击槌（DEEP_016，dbf 104523）：4 费 3/3 的死亡骑士武器。「吸血。冻结任何受到你的英雄伤害的角色。」
    /// 规则出处（Hearthstone Wiki 的 Quartzite Crusher 页，2026-12-15 下载原页读过）：28.4.0（2024-01-18）加入，无改动；
    /// 页面没有备注一节。吸血（685）在定义标签里：武器攻击的伤害来源是英雄，Character.TakeDamage 对英雄读
    /// HasLifeSteal（Hero.HasLifeSteal 含武器）。
    /// 「受到你的英雄伤害的角色」冻结在英雄造成伤害的事件上：DEAL_DAMAGE 的事件源是打出伤害的人，
    /// TriggerSource.HERO 限定是本方英雄（Trigger.Validate 的判定）；受伤的角色在伤害还开着的事件数据里
    /// （Game.CurrentEventData.EventTarget——TakeDamage 派发触发、跑任务时它还没关）。冻结点亮 FROZEN
    /// （Varden Dawngrasp 同一写法）。触发挂在武器上：从手牌打出（PlayWeapon）和 WeaponTask 装备都激活，
    /// 武器离开（Zone.Remove）即移除——锯齿符文剑 SW_075t 同一条路。
    /// </summary>
    internal static class QuartziteCrusher
    {
        internal const int DbfId = 104523;

        [LeagueCard("DEEP_016", DbfId, Version = "5136c01add5d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.DEAL_DAMAGE) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        // 事件数据里 EventTarget 是受伤的角色（EventSource 是英雄，已被 TriggerSource.HERO 限定过）。
                        if (game.CurrentEventData?.EventTarget is ICharacter hurt)
                            hurt[GameTag.FROZEN] = 1;
                    })
                }
            };
        }
    }
}
