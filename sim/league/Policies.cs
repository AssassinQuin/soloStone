using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 一个做决定的策略：拿到对局、该它做决定的玩家和合法决定的清单，返回其中一个。
/// 之后接神经网络的也是这个接口（那时输入要换成只含这个玩家看得见的信息）。
/// </summary>
public interface IPolicy
{
    string Name { get; }
    PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal);
}

/// <summary>按名字建一个策略。命令行和 proof 都从这里建；种子只决定它的随机部分。</summary>
public static class Policies
{
    public static IPolicy Create(string kind, int seed) => kind switch
    {
        "random" => new RandomPolicy(seed),
        "greedy" => new GreedyPolicy(seed),
        _ => throw new ArgumentException("unknown policy '" + kind + "'; use greedy or random", nameof(kind))
    };
}

/// <summary>每次在合法决定里随机挑一个。换牌全留。</summary>
public sealed class RandomPolicy : IPolicy
{
    private readonly Random _random;
    public string Name => "random";

    public RandomPolicy(int seed) => _random = new Random(seed);

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        if (player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
            return legal.OfType<ChooseTask>().OrderByDescending(task => task.Choices.Count).First();
        return legal[_random.Next(legal.Count)];
    }
}

/// <summary>
/// 简单的贪心策略，只为把对局快点打完、打得像样：能出的牌都出（先出贵的），法力有剩就用英雄技能，
/// 能换掉对面随从又不死就换，不然打脸。它不懂具体的卡，也不看隐藏信息。
/// </summary>
public sealed class GreedyPolicy : IPolicy
{
    private readonly Random _random;
    public string Name => "greedy";

    public GreedyPolicy(int seed) => _random = new Random(seed);

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        PlayerTask best = null;
        double bestScore = double.NegativeInfinity;
        foreach (var task in legal)
        {
            double score = Score(player, task);
            if (score > bestScore)
            {
                bestScore = score;
                best = task;
            }
        }
        return best;
    }

    private double Score(Controller player, PlayerTask task)
    {
        switch (task.PlayerTaskType)
        {
            case PlayerTaskType.CONCEDE:
                return -1000;
            case PlayerTaskType.CHOOSE:
                // 换牌全留（留下的清单越长越好）；别的选择随手挑一个，让对局有变化。
                if (task is ChooseTask choose && player.Choice?.ChoiceType == ChoiceType.MULLIGAN)
                    return 50 + choose.Choices.Count;
                return 50 + _random.NextDouble();
            case PlayerTaskType.PLAY_CARD:
                return 10 + (task.Source?.Cost ?? 0);
            case PlayerTaskType.HERO_POWER:
                return player.HandZone.IsFull ? -1 : 6;
            case PlayerTaskType.MINION_ATTACK:
            case PlayerTaskType.HERO_ATTACK:
                return Attack(player, task);
            case PlayerTaskType.END_TURN:
                return 0;
            default:
                return 9;   // 地标、随从身上的可激活效果、交易、备战
        }
    }

    private static double Attack(Controller player, PlayerTask task)
    {
        if (task.Target == player.Opponent.Hero)
            return 3 + (player.Opponent.Hero.Health <= 8 ? 2 : 0);
        if (task.Target is Minion defender && task.Source is Minion attacker)
        {
            int health = defender.Health + (defender.HasDivineShield ? 999 : 0);
            bool kills = attacker.AttackDamage >= health;
            bool survives = defender.AttackDamage < attacker.Health;
            if (kills && survives) return 5 + (defender.HasTaunt ? 1 : 0);
            return kills ? 1.5 : 0.5;
        }
        return 1;
    }
}
