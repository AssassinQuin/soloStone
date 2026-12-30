// 侏儒飞行员诺莉亚（TOY_100）在战斗伤害前锁定相邻随从，亡语独立结算。
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class GnomeliaSafePilot
    {
        internal const int DbfId = 109169;

        [LeagueCard("TOY_100", DbfId, Version = "27939c396a19")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[CombatRules.Cleave] = 1;
            card.Power = new Power { DeathrattleTask = new DamageTask(2, EntityType.ENEMIES) };
        }
    }
}
