using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 浮夸的大四学长（SCH_709，dbf 59916）：6 费 5/7 的中立普通随从。卡表文本「嘲讽。亡语：将一个5/7并具有嘲讽的幽灵置入你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Smug Senior 页，2026-12-14 下载原页读过）：卡面「Taunt. Deathrattle: Add a 5/7 Ghost with
    /// Taunt to your hand.」；补丁记录里没有卡面改动；页面没有备注一节。嘲讽在定义标签里。
    /// 鬼影学长（SCH_709t）是 6 费 5/7 嘲讽的衍生牌，把牌加进手牌走 AddCardTo（满手牌就烧掉，引擎的手牌上限路径自己处理）。
    /// </summary>
    internal static class SmugSenior
    {
        internal const int DbfId = 59916;
        internal const string Token = "SCH_709t";

        [LeagueCard("SCH_709", DbfId, Version = "179523ac8c52")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo(Token, EntityType.HAND) };
        }

        // 鬼影学长（SCH_709t，dbf 59917）：6 费 5/7 嘲讽，数值和关键字都在定义里，没有行为。
        [LeagueCard(Token, 59917, Version = "a684edfac4f5")]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
