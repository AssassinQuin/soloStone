using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 酸喉（AT_063，dbf 2633）：2 费 4/3 猎人传说随从，卡表文本「每当一个敌方随从受到伤害，便将其消灭。」
    // 上游套件把触发挂成「所有其他随从」（ALL_MINIONS_EXCEPT_SELF），己方随从受击也会被灭；
    // 卡面只说敌方：来源过滤改成 OP_MINIONS（Trigger.cs 按触发主人的对手判），消灭仍走事件目标。
    internal static class Acidmaw
    {
        [LeagueCard("AT_063", 2633, Version = "4a27b4c119ae", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = TriggerBuilder
                    .Type(TriggerType.TAKE_DAMAGE)
                    .SetTask(new DestroyTask(EntityType.TARGET))
                    .SetSource(TriggerSource.OP_MINIONS)
                    .GetTrigger()
            };
        }
    }
}
