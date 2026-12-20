using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 衰变飞弹（SCH_235，dbf 58976）：1 费法术。
    /// 「随机向敌方随从发射三枚飞弹，使其变形成为法力值消耗减少（1）点的随从。」
    /// 每枚飞弹：敌方场上随机挑一个随从，从引擎现成的同费牌池（MatchRandomPool.MinionsOfCost）
    /// 里挑一张费用恰好少 1 的随从牌，把它变过去（费用按原卡费用，不看当前费用）。
    /// 没有敌方随从、或没有费用少 1 的随从牌（包括 0 费随从）时，这一枚就落空；
    /// 三枚各选各的，前面的变形不影响后面的选择。
    /// </summary>
    internal static class DevolvingMissiles
    {
        internal const int DbfId = 58976;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1a0d3ae25643）。
        [LeagueCard("SCH_235", 58976, Version = "1a0d3ae25643")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Shoot) };
        }

        private static void Shoot(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            for (int missile = 0; missile < 3; missile++)
            {
                Minion[] enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToArray();
                if (enemies.Length == 0) return;
                Minion victim = enemies[game.Random.Next(enemies.Length)];
                if (!MatchRandomPool.For(game).TryMinionsOfCost(victim.Card.Cost - 1, out var pool) || pool.Count == 0)
                    continue;
                Card replacement = pool[game.Random.Next(pool.Count)];
                game.OnRandomHappened(enemies.Length > 1 || pool.Count > 1);
                ctx.Transform(victim.Id, replacement.Id);
            }
        }
    }
}
