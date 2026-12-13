using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 乐队经理精英牛头人酋长（ETC_080，dbf 90749）：4 费 4/4。「构筑时组建一支三张牌的乐队。战吼：发现其中一张！」
    /// 规则（Hearthstone Wiki 的 E.T.C., Band Manager，2026-12-12 查）：乐队正好三张，遵守普通构筑规则（职业；和主牌组
    /// 合计不超张数上限；奇利亚斯在黑名单里）；发现的牌从乐队里拿走，本场对局不再出现；乐队属于玩家而不属于这张牌，
    /// 复制来的、偷来的乐队经理也从自己的乐队里发现（没有乐队就发现不了）；乐队里的牌不算在牌库里。
    /// 所以流程是：第一次战吼三选一，第二次二选一，第三次就是那一张，乐队空了以后战吼没有选项、什么都不发生。
    /// 乐队的校验和拿取在 Actions/DeckbuildingRules（HasSideboard、Validate、TakeFromBand）；发现照上游 JAIL_831 的写法。
    /// 同一张牌在乐队里有两张时，发现里只列一次（照上游的写法；Wiki 没写重复时怎么列，这是我的读法）。
    /// </summary>
    internal static class EtcBandManager
    {
        [LeagueCard("ETC_080", 90749, Version = "b14b799bb655")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/etc-080/v1",
                // 卡面说「Discover」：选择按发现记，答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
                new DiscoverThenContinueTask((g, c, s, k) => DeckbuildingRules.Remaining(c, DeckbuildingRules.BandManager)
                    .Select(p => p.Card).Distinct(CardIdentity.Comparer).ToArray(), DiscoverRealRules.PrepareDiscover),
                new CustomTask((g, c, s, t, k) => DeckbuildingRules.TakeFromBand(c, k.Playables.FirstOrDefault()))) };
        }
    }
}
