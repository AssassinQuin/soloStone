// 洞察（DMF_054，dbf 61435）与已腐蚀洞察（DMF_054t，dbf 62151）：2 费牧师暗影法术「抽一张随从牌」，
// 腐蚀版多一句「并使其法力值消耗减少（2）点」。抽的是牌库里随机一张随从（wiki 的 Draw 页：抽牌从随机
// 排序的牌库顶抽、等概率抽中任何一张，条件抽牌即随机一张符合的；牌库没有随从就不抽、不吃疲劳）；
// 腐蚀版给抽到的那张挂实体级 −2 费效果（写法同 DMF_004 的 0 费赠礼），跟着卡走。腐化升级走
// HandProgressRules 的 HigherCostPlayed（TAG_SCRIPT_DATA_NUM_1 是导出的进度计数，OnHandEntry 校验）。
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Insight
    {
        [LeagueCard("DMF_054", 61435, Version = "19a18ef03ef9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
            card.HandProgress = new HandProgressDefinition("DMF_054t", 1, HandProgressMode.HigherCostPlayed);
            card.Power = new Power { PowerTask = EffectContext.Task(ctx =>
            {
                ctx.DrawWhere(entity => entity.Card.Type == CardType.MINION);
                return TaskState.COMPLETE;
            }) };
        }

        [LeagueCard("DMF_054t", 62151, Version = "805d79157b9f")]
        internal static void ConfigureCorrupted(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = EffectContext.Task(ctx =>
            {
                var drawn = ctx.DrawWhere(entity => entity.Card.Type == CardType.MINION);
                if (drawn != null)
                    new Effect(GameTag.COST, EffectOperator.SUB, 2).ApplyTo(drawn);
                return TaskState.COMPLETE;
            }) };
        }
    }
}
