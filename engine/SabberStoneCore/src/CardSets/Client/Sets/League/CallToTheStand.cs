using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 传唤出庭（MAW_027，dbf 79770）：1 费法术。「使你的对手随机从手牌中召唤一个随从。」
    /// 从对手手牌的随从牌里随机挑一张（g.OnRandomHappened 记一笔随机），从手牌取出、
    /// 走引擎现成的召唤块（Generic.SummonBlock，写法同 SummonStackTask）；对手没有随从牌，
    /// 或对手战场已满（场满时引擎的召唤照例不动，牌留在手里），就什么都不发生。
    /// </summary>
    internal static class CallToTheStand
    {
        internal const int DbfId = 79770;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8ae9bc4b5520）。
        [LeagueCard("MAW_027", 79770, Version = "8ae9bc4b5520")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var minions = c.Opponent.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                if (minions.Length == 0 || c.Opponent.BoardZone.IsFull) return;
                var pick = minions[g.Random.Next(minions.Length)];
                g.OnRandomHappened(true);
                pick.Zone.Remove(pick);
                Generic.SummonBlock(g, (Minion)pick, -1, s);
            }) };
        }
    }
}
