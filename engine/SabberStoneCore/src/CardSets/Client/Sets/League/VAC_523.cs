using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 混调师（VAC_523，dbf 106374）：3 费 2/3 中立史诗随从。卡表文本「<b>战吼：</b>制造一张法力值消耗为（1）的自定义药水牌。」
    /// 衍生牌 大师特调（VAC_523t，dbf 109439）：1 费法术，卡表文本「{0}{1}」——两个成分的文本拼在一起。
    /// 规则出处（Hearthstone Wiki 的 Mixologist 页，Notes，原页 2026-12-13 下载读过）：「Mixologist works exactly like
    /// Kazakus, but instead of picking between a 1, 5, and 10-Cost spell, you always craft a 1-Cost spell. The spell
    /// choices are same as Kazakus. Two effects are picked to combine into one spell. Though instead of generating
    /// Kazakus Potion, Mixologist generates Mixologist's Special, which is functionally identical.」
    /// 制造本身是这张卡独有的规则，声明成机制：Actions/PotionCraftRules.cs（两次选卡扎库斯的 1 费成分、第二次没有
    /// 第一次选中的、两个效果按卡扎库斯药水的顺序拼进一张药水），规则场景的 proof 是 tests/league/PotionCraftProof.cs。
    /// 成分牌是引擎自带的（GangsCardsGen 配的卡扎库斯行为，JAIL_504 的卡巴尔药水又校正过其中两张），在引擎自己的
    /// 进程里验过 9 张全有行为——card-VAC_523 这个 proof 把引擎的成分池整个断了一遍。
    /// </summary>
    internal static class Mixologist
    {
        internal const string CardId = "VAC_523", PotionId = "VAC_523t";

        [LeagueCard("VAC_523", 106374, Version = "eff749b0b70c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = PotionCraftRules.Craft(PotionId) };
        }

        // 大师特调只登记数值：打出时的效果和文本是制造的时候按选中的两个成分拼上去的
        // （GeneratedDefinitionRules.Potion 把两个成分的 PowerTask 串起来、文本拼起来、带上目标要求）。
        [LeagueCard("VAC_523t", 109439, Version = "49d7cacc2a0d")]
        internal static void ConfigurePotion(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
