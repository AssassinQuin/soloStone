using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CookieTheCook
    {

        // 曲奇的搅汤棒（DED_522t，dbf 66679）：「吸血」白板武器。2 攻、3 耐久（武器的耐久在卡表 health 里，加载时
        // CardLoader 补成 DURABILITY 标签）和吸血都在定义标签里，没有行为；不进任何随机池。
        [LeagueCard("DED_522t", 66679, Version = "31408a0b5464")]
        internal static void ConfigureRod(Card card)
        {
            card.Implemented = true;
        }
    }
}
