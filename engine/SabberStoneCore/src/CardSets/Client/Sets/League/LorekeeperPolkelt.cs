using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 博学者普克尔特（SCH_428）：「战吼：将你的牌库按法力值消耗由高到低重新排序。」
    /// 最贵的在牌库顶（Draw 抽的是牌库顶）。费用按当前费用读（官方机制说明：按现在的费用排，附魔算在内）。
    /// 相同费用的先后没有规则，先整库洗一遍再稳定排序，顺序随机（游戏的随机源）。
    /// SetEntity 只换数组槽位：区的成员没变，牌库光环不用重发；牌库内的顺序本来就不公开。
    /// </summary>
    internal static class LorekeeperPolkelt
    {
        internal const int DbfId = 60278;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 aaf93d395439）。
        [LeagueCard("SCH_428", 60278, Version = "aaf93d395439")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Reorder) };
        }

        private static void Reorder(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deck = controller.DeckZone;
            if (deck.IsEmpty) return;
            deck.Shuffle();
            game.OnRandomHappened(true);
            var sorted = deck.GetAll().OrderByDescending(p => p.Cost).ToArray();
            // 下标 0 是牌库底，Count-1 是牌库顶：升序数组倒着放回去，顶上是费用最高的。
            for (int i = 0; i < sorted.Length; i++)
                deck.SetEntity(i, sorted[sorted.Length - 1 - i]);
        }
    }
}
