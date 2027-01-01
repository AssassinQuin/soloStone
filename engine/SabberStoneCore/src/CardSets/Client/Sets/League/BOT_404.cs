using SabberStoneCore.Conditions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 香甜的灵力瓜（BOT_404，dbf 48524）：4 费德鲁伊史诗法术，卡表文本
    // 「从你的牌库中抽一张 7、8、9 和 10 费的随从牌。」
    // 上游套件只抽 7/8/9（buff 前的旧数值），卡面的 10 费那一段补上；某档没有对应随从时
    // DrawFromDeck 空过，四段互不影响。
    internal static class JuicyPsychmelon
    {
        [LeagueCard("BOT_404", 48524, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(7)),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(8)),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(9)),
                    ComplexTask.DrawFromDeck(1, SelfCondition.IsCost(10)))
            };
        }
    }
}
