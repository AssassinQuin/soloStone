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
    /// 水栖形态（TSC_654）：「探底。如果你在本回合中有足够的法力值使用选中的牌，则抽取这张牌。」
    /// 探底走引擎自己的 DredgeRules.Choose（看牌库底三张、选一张，选项绑着原实体）；
    /// 选中之后：剩下的法力够付这张牌当前的费用，就把牌库里的原实体抽上来，不够才照探底的规矩放到牌库顶
    /// （DredgeRules.PutOnTop 做的事）。牌库空就没有选择，什么都不发生。
    /// 挂着的选择是引擎的待回答决定；被别的效果间接施放时由引擎自己随机选完。
    /// </summary>
    internal static class AquaticForm
    {
        internal const int DbfId = 73774;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2c5785f3e9ee）。
        [LeagueCard("TSC_654", 73774, Version = "2c5785f3e9ee")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/tsc-654-aquatic-form/v1",
                DredgeRules.Choose(), DrawIfAffordable) };
        }

        private static readonly ISimpleTask DrawIfAffordable = new CustomTask((g, c, s, t, k) => {
            var offer = k.Playables.LastOrDefault();
            if (offer == null || !g.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var real) || real.Zone != c.DeckZone) return;
            if (c.RemainingMana >= real.Cost) Generic.Draw(c, real);
            else c.DeckZone.PutOnTop(real);
        });
    }
}
