using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WickedWhispers
    {

        // 夜幕降临（DMF_119e，dbf 61883）：「+1/+1.」附魔，只作为本卡打出的附魔出现（typed Effect：ATK/HEALTH 各 ADD 1）。
        [LeagueCard("DMF_119e", 61883, Version = "bb444a507b5c")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }
    }
}
