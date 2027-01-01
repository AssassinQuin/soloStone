using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AmorphousSlime
    {

        // 变形中（RLK_540e，dbf 97829）：「Discarded {0}.」只是个记号，没有数值。
        [LeagueCard("RLK_540e", 97829, Version = "59e47cc4885a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
