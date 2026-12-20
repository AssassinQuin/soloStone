using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 搜魂者（MAW_004）：「战吼：将本随从与你对手牌库中的一个随机随从互换。」
    /// 互换走 SwapRules.ExchangeBoardAndDeck：搜魂者 Reset 后洗回对手牌库的随机位置，对手的随从
    /// 从它原来的格子下场。对手牌库里没有随从就不发动。放回去的位置是随机的——卡面没说放回哪里，
    /// 这是假设。
    /// </summary>
    internal static class SoulSeeker
    {
        internal const int DbfId = 79546;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b32b60113021）。
        [LeagueCard("MAW_004", 79546, Version = "b32b60113021")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Swap) };
        }

        private static void Swap(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = controller.Opponent.DeckZone.Where(p => p is Minion).ToArray();
            if (pool.Length == 0 || !(source is Minion seeker)) return;
            var taken = pool[game.Random.Next(pool.Length)];
            game.OnRandomHappened(true);
            SwapRules.ExchangeBoardAndDeck(seeker, taken);
        }
    }
}
