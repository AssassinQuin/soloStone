using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ManaBurn
    {

        // 衍生附魔：挂在对手身上的一对回合触发（减、加回、退场）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d84a565ffb99）。
        [LeagueCard("BT_753e", 58608, Version = "e4344a42cc41")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    // 附魔的控制者是施法的一方，对手回合也要响：EitherTurn 放行任意一方的回合事件。
                    new Trigger(TriggerType.TURN_START) {
                        EitherTurn = true,
                        TriggerSource = TriggerSource.ALL, FastExecution = true, RemoveAfterTriggered = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            // 附魔实体的控制者是施法的一方，水晶加减要落在附魔的目标（对手）身上。
                            if (!(s is Enchantment timer) || !(timer.Target is Controller victim)
                                || timer[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) return;
                            timer[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                            Generic.ChangeManaCrystal.Invoke(victim, -2, false);
                        })
                    },
                    new Trigger(TriggerType.TURN_END) {
                        EitherTurn = true,
                        TriggerSource = TriggerSource.ALL, FastExecution = true,
                        SingleTask = new CustomTask((g, c, s, t, stack) => {
                            if (!(s is Enchantment timer) || !(timer.Target is Controller victim)
                                || timer[GameTag.TAG_SCRIPT_DATA_NUM_1] != 1) return;
                            timer[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
                            Generic.ChangeManaCrystal.Invoke(victim, 2, false);
                            RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                        })
                    })
            };
        }
    }
}
