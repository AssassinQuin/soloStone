using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 火成熔岩吞食者（TID_714）：「嘲讽。战吼：探底。获得等同于选中的牌的法力值消耗的护甲值。」
    /// 探底用引擎现成的 Actions.DredgeRules：看牌库底 3 张选 1 张放到牌库顶（不足给现有的张数，
    /// 牌库空就没有选择），选项是牌库底那几张原实体的替身，顺序同液压压裂，下标 0（最底下）排在最前。
    /// 选定后按选中的那张原实体的当前费用给护甲（牌库里被减过费的按减过的算，0 费就是 0 点），
    /// 再把它放到牌库顶。战吼带选择，所以走 DecisionBattlecryTask：手里打出时挂起等玩家回答
    /// （对局外面用 GetPendingDecisions / TryAnswer），被别的效果间接触发时由引擎自动选。
    /// </summary>
    internal static class IgneousLavagorger
    {
        internal const int DbfId = 75631;

        /// <summary>探底、护甲、放回牌库顶这三步的挂起配方键，模块名带版本。</summary>
        private const string RecipeKey = "league/tid-714/v1";

        // 2026-12-20 起转标准单卡指纹登记（行 fp ede88d5a635f；原在 LeagueCards.cs 的旧表里，无指纹钉）。
        [LeagueCard("TID_714", DbfId, Version = "ede88d5a635f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new DecisionBattlecryTask(RecipeKey,
                    DredgeRules.Choose(),
                    GainArmorOfChosen,
                    DredgeRules.PutOnTop())
            };
        }

        // 第 2 步：栈里最后一个是选中的替身，DiscoverRealRules.BoundEntity 记着牌库里那张原实体的编号。
        // 按它的当前费用给护甲；那一张已经不在牌库里（被别的效果动过）就什么都不给。
        private static readonly ISimpleTask GainArmorOfChosen = new CustomTask((g, c, s, t, stack) => {
            var offer = stack.Playables?.LastOrDefault();
            if (offer == null || offer[DiscoverRealRules.BoundEntity] == 0) return;
            var chosen = g.IdEntityDic[offer[DiscoverRealRules.BoundEntity]];
            if (chosen.Zone != c.DeckZone) return;
            new ArmorTask(chosen.Cost).Process(g, c, s, t, stack);
        });
    }
}
