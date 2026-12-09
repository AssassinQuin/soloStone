using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狂野联赛卡的行为登记表，经 <see cref="EffectModules.ApplyLeague"/> 进来（Loader.CardContainer 在
    /// LeagueFacts.Bind 之后调用）。联赛自己的新卡和代币没有校正定义，走 <c>register</c>；
    /// 校正卡走 <c>registerId</c>：拿的是校正版，配上去的新 Power 动不到注册表那张，普通对局仍是自带行为。
    /// </summary>
    internal static class LeagueCards
    {
        internal static void Apply(Action<int, string, Action<Card>> register, Action<string, Action<Card>> registerId)
        {
            registerId("LOOT_017", DarkPact.Configure);
        }
    }
}
