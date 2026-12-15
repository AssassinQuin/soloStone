using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 魔鬼交易（RLK_211，dbf 84240）：5 费恶魔猎手法术。「召唤两个3/3并具有吸血的邪能邪犬。如果你的牌库中没有随从牌，再召唤两个。」
    /// 规则出处（Hearthstone Wiki 的 Deal with a Devil 页，2026-12-15 下载原页读过）：25.0.0（2022-11-29）加入；
    /// 28.6.2（2024-02-22）把最后一句从「summon another」改成「summon two more」（页面补丁记录原文），和现在的卡面一致；
    /// 页面没有备注一节。
    /// 满场能召几只召几只：SummonTask 自己停在满场（AGENTS.md 的坑条目，不停会 ZoneException）。
    /// 「如果你的牌库中没有随从牌」读 DeckZone 里没有 MINION 类型的牌；召唤不动牌库，两步先后无影响。
    /// 衍生物邪能邪犬在下面。
    /// </summary>
    internal static class DealWithADevil
    {
        internal const int DbfId = 84240;

        [LeagueCard("RLK_211", DbfId, Version = "d235e47dbc25")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    new SummonTask("RLK_211t", 2).Process(game, controller, source, null, stack);
                    if (!controller.DeckZone.Any(p => p.Card.Type == CardType.MINION))
                        new SummonTask("RLK_211t", 2).Process(game, controller, source, null, stack);
                })
            };
        }

        // 邪能邪犬（RLK_211t，dbf 86611）：3 费 3/3 的恶魔，吸血（685）在定义标签里，没有行为；不进任何随机池。
        [LeagueCard("RLK_211t", 86611, Version = "bbfb2af10ab9")]
        internal static void ConfigureFelfiend(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
