using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 米诺陶牛头人（TTN_466，dbf 97678）：6 费 5/5 的战士稀有随从，突袭。
    /// 「每当本随从造成伤害时，获得等量的护甲值。」
    /// 规则出处（Hearthstone Wiki 的 Minotauren 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现。「本随从造成伤害」挂在 DEAL_DAMAGE 上（TriggerSource.SELF，事件源是打出伤害的人），
    /// 伤害量在还开着的事件数据里（EventNumber）；突袭进场当回合的攻击和反击造成的伤害都算
        /// （还手是它打出的伤害，同荣誉消灭一族的口径）。护甲走 Character.GainArmor（引擎在这里发
        /// 护甲事件、记 facts）。打多少得多少：对有护甲的英雄打 5，得 5（伤害按打出的算，护甲吸收也算）——
        /// 引擎 2026-12-20 起在 Character.TakeDamage 里给伤害触发装 dealt（掉血 + 掉甲）；
        /// 此前护甲全吸收时 EventNumber 是 0，这一段拿不到护甲（阿尔玛斯军械匠一族同一处受益）。
    /// </summary>
    internal static class Minotauren
    {
        internal const int DbfId = 97678;

        [LeagueCard("TTN_466", DbfId, Version = "b9a076087113")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.DEAL_DAMAGE) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        int amount = game.CurrentEventData?.EventNumber ?? 0;
                        if (amount > 0)
                            controller.Hero.GainArmor((IPlayable)source, amount);
                    })
                }
            };
        }
    }
}
