using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{

    // 符文研习（SCH_270e，dbf 59700）：附魔「Your next Spell Damage minion costs (1) less.」。
    // 挂在玩家身上，手牌光环把法术伤害随从牌便宜 (1)；打出一张法术伤害随从时整个撤掉
    // （DMF_057o 同一条写法）。没有「本回合」，行里也没有一回合效果标签，常驻到被消费。
    internal static class RunicStudies
    {
        [LeagueCard("SCH_270e", 59700, Version = "9088ad5781b5")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) {
                    Condition = new SelfCondition(p => p is Minion && p[GameTag.SPELLPOWER] >= 1),
                    RemoveTrigger = (TriggerType.PLAY_MINION,
                        new SelfCondition(p => p[GameTag.SPELLPOWER] >= 1))
                }
            };
        }
    }
}
