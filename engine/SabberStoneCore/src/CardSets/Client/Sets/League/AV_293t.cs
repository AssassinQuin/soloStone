using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WingCommanderMulverick
    {

        // 突袭双足飞龙（AV_293t，dbf 71263）：2 费 2/2 突袭的衍生随从。数值和突袭都在卡表行里（791=1），
        // 这里只登记行为存在。
        [LeagueCard("AV_293t", 71263, Version = "8aafb2963c80")]
        internal static void ConfigureWyvern(Card card)
        {
            card.Implemented = true;
        }
    }
}
