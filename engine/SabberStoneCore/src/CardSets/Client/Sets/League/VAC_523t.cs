using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Mixologist
    {

        // 大师特调只登记数值：打出时的效果和文本是制造的时候按选中的两个成分拼上去的
        // （GeneratedDefinitionRules.Potion 把两个成分的 PowerTask 串起来、文本拼起来、带上目标要求）。
        [LeagueCard("VAC_523t", 109439, Version = "ee46842ca74d")]
        internal static void ConfigurePotion(Card card)
        {
            card.Implemented = true;
        }
    }
}
