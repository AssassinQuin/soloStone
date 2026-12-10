using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.DRG
{
    /// <summary>
    /// 天空劫掠者（DRG_024，战士 1 费 1/2）：「战吼：随机一张海盗加入手牌。」
    /// 照「随机一张 + AddStackTo(HAND)」的既有链写（KaraCardsGen 的随机法术、GvG 的随机随从同款）；
    /// 池子是引擎自己的随机池，只出可收集卡，类型随从、种族海盗。
    /// </summary>
    internal static class SkyRaider
    {
        internal const int DbfId = 55005;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = StateTaskList.Chain(
                    new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.PIRATE),
                    new AddStackTo(EntityType.HAND))
            };
        }
    }
}
