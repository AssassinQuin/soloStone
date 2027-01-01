using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class InterstellarStarslicer
    {

        // 星际圣契附加效果（GDB_726e，dbf 110574，斩星巨刃的附魔）：卡表文本「Your Librams cost (1) less this game.」
        [LeagueCard("GDB_726e", 110574, Version = "fa47a2681b43")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = FamilyRules.CostLess(CardFamily.Libram, 1) };
        }
    }
}
