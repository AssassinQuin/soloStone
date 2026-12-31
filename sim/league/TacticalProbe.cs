using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>单个抽样世界内的获胜动作键序列和实际尝试动作数，未找到时序列为空。</summary>
public sealed record TacticalCandidate(IReadOnlyList<string> Actions, int Attempts);

/// <summary>离线探测同回合组合。抽样世界和随机流只代表一个分支，结果不能直接作为必杀标签。</summary>
public static class TacticalProbe
{
    /// <summary>在固定公开池样本中按动作预算深搜，遇到换人决策、换回合或深度上限即停。</summary>
    public static TacticalCandidate Find(Game game, int seed, int budget, int maxDepth, float[] belief = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(budget);
        if (maxDepth is < 1 or > Runner.MaxActionsPerTurn) throw new ArgumentOutOfRangeException(nameof(maxDepth));
        if (budget == 0 || game.State == State.COMPLETE || game.Step == Step.BEGIN_MULLIGAN)
            return new TacticalCandidate(Array.Empty<string>(), 0);

        var sample = WorldSampler.Sample(game, game.CurrentOpponent, belief, null, unchecked((ulong)seed), strictPool: true);
        Game world = game.CloneForSimulation(unchecked(seed * 6364136223846793005L + 1442695040888963407L));
        Archetypes.CopyOriginalDeck(game.CurrentPlayer, world.CurrentPlayer);
        HiddenZoneRules.Install(world, world.CurrentOpponent, sample);
        int actor = game.CurrentPlayer.PlayerId;
        int attempts = 0;
        var path = new List<string>();
        bool Explore(Game parent)
        {
            var moves = Runner.Legal(parent);
            for (int i = 0; i < moves.Count && attempts < budget; i++)
            {
                var move = moves[i];
                if (move is EndTurnTask || move.Controller.PlayerId != actor || Runner.BlankId(move) != null) continue;
                attempts++;
                string key = Runner.Key(move, parent);
                // 沿用该世界的随机流。任务持有父局面的实体，必须在副本重新获取并核对。
                Game next = parent.CloneExact();
                Archetypes.CopyOriginalDeck(parent.CurrentPlayer, next.CurrentPlayer);
                var options = Runner.Legal(next);
                if (i >= options.Count || Runner.Key(options[i], next) != key || !Runner.Act(next, options[i])) continue;
                if (next.Turn != game.Turn) continue;
                path.Add(key);
                if (next.State == State.COMPLETE)
                {
                    var owner = next.Player1.PlayerId == actor ? next.Player1 : next.Player2;
                    if (owner.PlayState == PlayState.WON) return true;
                }
                else if (path.Count < maxDepth && next.CurrentPlayer.PlayerId == actor && attempts < budget
                    && Explore(next)) return true;
                path.RemoveAt(path.Count - 1);
            }
            return false;
        }

        Explore(world);
        return new TacticalCandidate(path.ToArray(), attempts);
    }
}
