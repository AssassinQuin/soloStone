using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{

    // 「Costs (3) less.」（BT_601e，dbf 58605，卡表行原样）：行进了 tokens.txt（2026-12-19），从构造定义转正规登记。
    internal static class SkullDiscount
    {
        [LeagueCard("BT_601e", 58605, Version = "00eb28a32191")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(-3)) };
        }
    }
}
