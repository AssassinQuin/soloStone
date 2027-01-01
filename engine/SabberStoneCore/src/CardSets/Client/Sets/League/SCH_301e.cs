using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class RuneDagger
    {

        // 符文能量（SCH_301e，dbf 59950）：附魔「You have Spell Damage +1 this turn.」。挂在英雄身上，
        // 带多少、哪回合给的记在自己身上（NUM_1、NUM_2，GetInstance 从 AddEnchantmentBlock 的两个数带入）；
        // 回合结束（双方都看，EitherTurn）在「这份是这个回合给的」时扣回去并退场（AV_204e 同一条写法）。
        [LeagueCard("SCH_301e", 59950, Version = "548637cb76b4")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    FastExecution = true,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        if (!(s is Enchantment buff) || !(buff.Target is Hero hero)) return;
                        int given = buff[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (given <= 0 || buff[GameTag.TAG_SCRIPT_DATA_NUM_2] != g.Turn) return;
                        buff[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        hero[GameTag.SPELLPOWER] -= given;
                        RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                    })
                }
            };
        }
    }
}
