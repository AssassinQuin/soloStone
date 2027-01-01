using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class KurtrusDemonRender
    {

        // 陨烬之力（AV_204e，dbf 66956）：附魔「+2 Attack this turn.」。挂在英雄身上，带多少、哪回合给的记在自己身上
        // （NUM_1、NUM_2，GetInstance 从 AddEnchantmentBlock 的两个数带入）；回合结束（双方都看，EitherTurn）在「这份
        // 攻击是这个回合给的」时扣回去并退场（写法同灰烬使者的 ManaBurn、奥丁的 TTN_811e）。回合结束触发发出时结束方
        // 还是 CurrentPlayer（Game.MainEnd 在 MainNext 换人之前），扣武器那一份再扣这份攻击，武器不写进基础值。
        [LeagueCard("AV_204e", 66956, Version = "299267cacdbe")]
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
                        int weapon = g.CurrentPlayer == c ? hero.Weapon?.AttackDamage ?? 0 : 0;
                        hero.AttackDamage = hero.AttackDamage - weapon - given;
                        RemoveEnchantmentTask.Task.Process(g, c, s, t, stack);
                    })
                }
            };
        }
    }
}
