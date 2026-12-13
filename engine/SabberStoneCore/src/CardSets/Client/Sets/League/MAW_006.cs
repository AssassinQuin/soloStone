using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 异议（MAW_006，dbf 79548）：3 费的法师奥秘。卡表文本「奥秘：当你的对手使用一张随从牌时，反制该随从。」
    /// 规则出处（Hearthstone Wiki 的 Objection! 页，2026-12-13 下载原页读过；这张卡没有蓝贴）：卡面「Secret: When your
    /// opponent plays a minion, Counter it.」；页面补丁记录「Patch 25.4.0.165029 (2023-02-14): Fixed a bug where both
    /// Blademaster Okani and Objection can both Counter the same minion played (thus wasting one of the Counter effects).」
    /// ——一张牌只用掉一个反制。
    /// 它在秘密区里的时候就是挂着的反制（卡在这里声明 card.Counters，反制怎么找、怎么翻开在 Actions/CounterRules）：
    /// 对手打出的下一张随从牌被反制，秘密翻开、进墓地。效果施放的法术不经过打出，不被它拦。
    /// 近似：被反制的随从不触发任何「打出随从」的触发，包括同一张牌本该触发的别的秘密。页面补丁记录「Patch 36.4.0.250339
    /// (2026-08-25): Fixed a bug where Objection! could trigger before Double Cross, preventing Double Cross from resolving
    /// correctly.」说的是另一个秘密照常结算；引擎里没有随从进战场，就没有触发。记在追踪表第 9 节。
    /// </summary>
    internal static class Objection
    {
        [LeagueCard("MAW_006", 79548, Version = "8a0e3c5a28c1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 秘密进秘密区时引擎只点亮它自己的触发（Actions/CastSpell）：它没有触发，留一个空的 Power 即可。
            card.Power = new Power();
            card.Counters = CardType.MINION;
        }
    }
}
