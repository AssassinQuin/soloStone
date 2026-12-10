using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 黑水弯刀（DED_004）：「可交易。在你交易此牌后，使你手牌中的一张法术牌的法力值消耗减少（1）点。」
    /// 近似版：只做了「可交易」。交易本身是引擎自带的机制（TradeCardTask，看卡牌数据里的可交易标签），
    /// 不用另写；「交易此牌后」的那一下没有做——引擎没有交易触发（TriggerType 里没有交易，TradeCardTask 也不发事件），
    /// 手牌里的法术不会被减费。补上它要给引擎加一个交易触发，不在这补卡的范围里。
    /// </summary>
    internal static class BlackwaterCutlass
    {
        internal const int DbfId = 65597;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 没有行为可配：数值（1 费 2/2）和可交易都来自 facts。
        }
    }
}
