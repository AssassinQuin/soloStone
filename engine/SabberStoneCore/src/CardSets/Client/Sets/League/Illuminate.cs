using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 金光闪耀（TSC_210）：「探底。如果选中的是法术牌，使其法力值消耗减少（3）点。」
    /// 探底走引擎的 DredgeRules：看牌库底三张选一张放到牌库顶；之后选中的那张还在牌库里并且是法术，就给它减 3 费
    /// （引擎的费用修正 CostRules.AddModifier，一直带着，抽到手里、回到牌库都还在）。牌库是空的就什么都不做。
    /// </summary>
    internal static class Illuminate
    {
        internal const int DbfId = 72482;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d14320b96ced）。
        [LeagueCard("TSC_210", 72482, Version = "d14320b96ced")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DecisionSpellTask("league/tsc-210/v1",
                    DredgeRules.Choose(),
                    DredgeRules.PutOnTop(),
                    new CustomTask((g, c, s, t, stack) => {
                        var offer = stack.Playables?.LastOrDefault();
                        if (offer != null && g.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var real)
                            && real.Zone == c.DeckZone && real.Card.Type == CardType.SPELL)
                            CostRules.AddModifier((Playable)real, EffectOperator.SUB, 3);
                    }))
            };
        }
    }
}
