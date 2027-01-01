using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LibramOfJustice
    {

        // 正义制裁（BT_011e，dbf 56405）：卡表文本「生命值变为1。」正义圣契的附魔，照平等 EX1_619e 的写法。
        [LeagueCard("BT_011e", 56405, Version = "1b876048816a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) };
        }
    }
}
