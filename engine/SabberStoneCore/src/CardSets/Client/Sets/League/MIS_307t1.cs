using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MurlocGrowfin
    {

        // 巨型水宝宝鱼人（MIS_307t1）：8 费 8/8，同一个战吼；没有巨型化。
        [LeagueCard("MIS_307t1", 108627, Version = "bea5c4fc2cfa")]
        internal static void ConfigureGigantic(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = SummonTinyfin };
        }
    }
}
