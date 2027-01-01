using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 恐鳞（AT_063t，dbf 2634）：2 费 4/3 猎人传说随从，卡表文本「在你的回合结束时，对所有敌人造成 1 点伤害。」
    // 上游套件打的是「所有其他随从」（ALLMINIONS_NOSOURCE），己方随从也挨打；卡面只说敌人，
    // 目标改成 EntityType.ENEMIES（对方的随从和英雄），回合结束触发照旧（Drakkari 双发照常生效）。
    internal static class Dreadscale
    {
        [LeagueCard("AT_063t", 2634, Version = "a880194f0510", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = TriggerBuilder
                    .Type(TriggerType.TURN_END)
                    .SetTask(new DamageTask(1, EntityType.ENEMIES))
                    .GetTrigger()
            };
        }
    }
}
