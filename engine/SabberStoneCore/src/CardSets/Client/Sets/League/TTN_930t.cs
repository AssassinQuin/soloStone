using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class FrostLotusSeedling
    {

        // 雪莲成株（TTN_930t）：抽两张牌，获得 10 点护甲值。
        [LeagueCard("TTN_930t", 97628, Version = "a245871d2b4d")]
        internal static void ConfigureBlossom(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = DrawAndArmor(2, 10) };
        }
    }
}
