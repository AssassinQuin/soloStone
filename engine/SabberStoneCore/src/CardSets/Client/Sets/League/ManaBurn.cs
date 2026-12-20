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
    /// <summary>
    /// 法力燃烧（BT_753，dbf 58610）：1 费法术。「下个回合，你的对手减少两个法力水晶。」
    /// 施放时把衍生附魔 BT_753e 挂到对手玩家身上（Generic.AddEnchantmentBlock）。附魔带一对触发：
    /// 任一回合开始时若还没减过，就减 2 个水晶（减到 0 为底，Generic.ChangeManaCrystal 负数封底），
    /// 任一回合结束时若减过，就加回 2 个（10 个封顶）然后退场。施放发生在我方回合，附魔装上后
    /// 事件流里的下一个回合开始就是对手的：先减、其回合结束时加回，正好覆盖对手的一个回合。
    /// 回合结束的加回带记号（TAG_SCRIPT_DATA_NUM_1）：我方回合结束时先空跑一次（还没减过），
    /// 不自移除、等对手回合结束时才结算。连烧两次是两份附魔、各减各的，也各加各的。
    /// </summary>
    internal static class ManaBurn
    {
        internal const int DbfId = 58610;
        internal const int EnchantDbfId = 58608;
        internal const string EnchantId = "BT_753e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bc1ea1e95f17）。
        [LeagueCard("BT_753", 58610, Version = "bc1ea1e95f17")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c.Opponent)) };
        }

        // 衍生附魔：挂在对手身上的一对回合触发（减、加回、退场）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d84a565ffb99）。
        [LeagueCard("BT_753e", 58608, Version = "d84a565ffb99")]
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
