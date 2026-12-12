using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 滑冰元素（TOY_375，dbf 103348）：5 费 3/4 元素。「微型化。战吼：冻结一个敌方随从。获得等同于其攻击力的护甲值。」
    /// 微型化（Miniaturize）是从手牌打出时的效果（Actions/OnPlayRules）：打出来以后、战吼之前，往手里加一张 1 费 1/1 的微型版
    /// TOY_375t，落在这张牌原来在手里的位置；不是从手牌打出来的（被召唤）就不加。微型版有同一个战吼，没有微型化。
    /// 护甲值照冻结那个随从结算时的攻击力。
    /// </summary>
    internal static class SleetSkater
    {
        [LeagueCard("TOY_375", 103348, Version = "80a0b5f6656a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.OnPlayAdds = new[] { "TOY_375t" };
            ConfigureSkater(card);
        }

        // 微型滑冰元素（TOY_375t）：1 费 1/1，同一个战吼。
        [LeagueCard("TOY_375t", 103349, Version = "081fce245ba3")]
        internal static void ConfigureMini(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            ConfigureSkater(card);
        }

        private static void ConfigureSkater(Card card)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                ComplexTask.Freeze(EntityType.TARGET),
                new CustomTask((g, c, s, t, k) => {
                    if (t is Minion frozen && frozen.Zone == frozen.Controller.BoardZone)
                        new ArmorTask(frozen.AttackDamage).Process(g, c, s, null, k);
                })) };
        }
    }
}
