using SabberStoneCore.Enchants;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 小丑鱼车（TID_004e，dbf 77566）：「你的下两张鱼人牌的法力值消耗减少（2）点。」
    /// 挂在控制者身上的充能附魔（TAG_SCRIPT_DATA_NUM_1 记剩余张数，TID_004 挂上时写 2）：
    /// 手牌光环把 TID_004e2 带到手牌里的每张鱼人牌上；每打出一张己方鱼人牌扣一格（自己的那次出牌不算），用完撤掉。
    /// </summary>
    internal static class ClownfishCar
    {
        [LeagueCard("TID_004e", 77566, Version = "3382e0683097")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, "TID_004e2") {
                    Condition = new SelfCondition(p => p.Card.IsRace(Race.MURLOC))
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(Consume)
                }
            };
        }

        private static void Consume(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Enchantment actor) || t == null || actor.Creator == null || t.Id == actor.Creator.Id) return;
            if (!t.Card.IsRace(Race.MURLOC)) return;
            int left = actor[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = left;
            if (left <= 0) actor.Remove();
        }
    }
}
