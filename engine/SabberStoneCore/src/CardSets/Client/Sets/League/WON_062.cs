// 暗影投弹手（WON_062）的战吼沿用双方英雄的批量伤害结算。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Shadowbomber
    {
        [LeagueCard("WON_062", 102596, Version = "44b19849364a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DamageTask(3, EntityType.HEROES) };
        }
    }
}
