using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class PhotonCannon
    {

        // 灵能之力（SC_755e，dbf 113235，光子炮台的奖励）：卡表文本「Your Protoss minions cost (1) less this game.」
        [LeagueCard("SC_755e", 113235, Version = "d82c91037e6d")]
        internal static void ConfigureReward(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = FamilyRules.CostLess(CardFamily.Protoss, 1, CardType.MINION) };
        }
    }
}
