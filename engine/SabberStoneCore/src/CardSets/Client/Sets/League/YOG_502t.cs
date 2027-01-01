using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Sanitize
    {

        // 熔锻后的清理污染（YOG_502t）：先获得 3 点护甲值，再照护甲值伤害。
        [LeagueCard("YOG_502t", 100876, Version = "eb4837c0d848")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ArmorDamage(true) };
        }
    }
}
