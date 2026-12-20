using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 深海来客（TSC_940）：「使你牌库底五张牌的法力值消耗减少（3）点，然后探底。」
    /// 先给牌库底 5 张（不足就现有的张数）各挂一张附魔 TSC_940e2（费用减 3，最低到 0），
    /// 走 Generic.AddEnchantmentBlock：附魔留在原实体上，之后抽上手、被探底选中都还是减过的费用。
    /// 然后探底，用引擎现成的 Actions.DredgeRules（同火成熔岩吞食者），选项显示的就是减过之后的费用。
    /// 法术带选择，所以走 DecisionSpellTask：手里打出时挂起等玩家回答，被别的效果间接施放时由引擎自动选。
    /// </summary>
    internal static class FromTheDepths
    {
        internal const int DbfId = 72588;
        internal const int EnchantDbfId = 74747;
        internal const string EnchantId = "TSC_940e2";

        /// <summary>减费、探底两步的挂起配方键，模块名带版本。</summary>
        private const string RecipeKey = "league/tsc-940/v1";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 853f8f83ae45）。
        [LeagueCard("TSC_940", 72588, Version = "853f8f83ae45")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                ReduceBottomFive, DredgeRules.Choose(), DredgeRules.PutOnTop()) };
        }

        // 衍生附魔：法力值消耗减少（3）点。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 03630d4a41bc）。
        [LeagueCard("TSC_940e2", 74747, Version = "03630d4a41bc")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(3)) };
        }

        // 牌库底五张：DeckZone 下标 0 是最底下的那张。
        private static readonly ISimpleTask ReduceBottomFive = new CustomTask((g, c, s, t, stack) => {
            foreach (var card in c.DeckZone.Take(5))
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, card);
        });
    }
}
