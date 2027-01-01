using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LibramOfJustice
    {

        // 迟到的正义（BT_011t，dbf 57738）：1 费 1/4 的武器（耐久在定义行 HEALTH=4 里），白板，没有行为。
        [LeagueCard("BT_011t", 57738, Version = "5e26d5156ad5")]
        internal static void ConfigureWeapon(Card card)
        {
            card.Implemented = true;
        }
    }
}
