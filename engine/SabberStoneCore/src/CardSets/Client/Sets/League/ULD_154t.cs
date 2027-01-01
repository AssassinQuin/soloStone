using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 土狼（ULD_154t，dbf 53923）：土狼头领（ULD_154）战吼召唤的两只 2/2 白板土狼；自带文件里的定义和卡表一致，没有卡表行。
    /// </summary>
    internal static class LeagueCard_ULD_154t
    {
        [LeagueCard("ULD_154t", 53923, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
        }
    }
}
