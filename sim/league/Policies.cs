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

/// <summary>建策略时要的额外几样：网络策略要的模型文件和采样温度。别的策略不看。</summary>
public sealed class PolicySettings
{
    public string Model { get; init; }
    public double Temperature { get; init; }
}

/// <summary>
/// 按名字建一个策略。命令行和 proof 都从这里建；种子只决定它的随机部分。
/// greedy、random 是不懂牌的；line-boarlock 是野猪术的线策略（老师）；neural 读一个 ONNX 模型文件，要 <see cref="PolicySettings.Model"/>。
/// </summary>
public static class Policies
{
    public static IPolicy Create(string kind, int seed, PolicySettings settings = null) => kind switch
    {
        "random" => new RandomPolicy(seed),
        "greedy" => new GreedyPolicy(seed),
        "line-boarlock" => new BoarlockLinePolicy(new GreedyPolicy(seed)),
        "neural" => new NeuralPolicy(settings?.Model, seed, settings?.Temperature ?? 0),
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
/// 空转保护：一张牌打出后对局里什么都看不到变化（0 费的「可重复」法术，场上又没有它要打的目标），
/// 这一回合里就不再出它。没有这条，它会一直出下去，一个回合几百个动作，对局被判成卡住
/// （2026-12-12 扫描术士牌表，种子 270：AV_285 连打了三百多次）。
/// 回手的牌：打出去又回到手里的牌（无穷香蕉）每打一次目标都变大一点，空转保护拦不住它，它不花法力时也停不下来
/// （2026-12-13 整张矩阵，第 25 回合同一个动作三十次）。一回合里最多打 <see cref="RepeatablePlays"/> 次，之后当它空闲。
/// </summary>
public sealed class GreedyPolicy : IPolicy
{
    /// <summary>一回合里一张打出去又回到手里的牌最多打几次。</summary>
    public const int RepeatablePlays = 3;

    private readonly Random _random;
    private readonly HashSet<string> _idle = new HashSet<string>();   // 这一回合里打出后什么都没变的牌
    private readonly Dictionary<string, int> _repeated = new Dictionary<string, int>();   // 这一回合里回手的牌打了几次
    private Game _lastGame;
    private int _turn = -1;
    private Controller _lastPlayer;
    private string _lastCard, _lastState;
    private int _lastCopies;   // 上一次出牌前出牌的人手里同名的牌有几张
    public string Name => "greedy";

    public GreedyPolicy(int seed) => _random = new Random(seed);

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        string state = Seen(player);
        if (!ReferenceEquals(game, _lastGame) || game.Turn != _turn)
        {
            _lastGame = game; _turn = game.Turn;
            _idle.Clear(); _repeated.Clear(); _lastCard = null;
        }
        else if (_lastCard != null && ReferenceEquals(player, _lastPlayer))
        {
            if (state == _lastState)
                _idle.Add(_lastCard);          // 上一次出的那张牌没有留下任何看得见的变化
            else if (player.HandZone.Count(card => card.Card.Id == _lastCard) >= _lastCopies)
                _repeated[_lastCard] = (_repeated.TryGetValue(_lastCard, out int times) ? times : 0) + 1;   // 打出去又回到手里
        }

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
        _lastPlayer = player;
        _lastCard = best != null && best.PlayerTaskType == PlayerTaskType.PLAY_CARD ? best.Source?.Card.Id : null;
        _lastCopies = _lastCard == null ? 0 : player.HandZone.Count(card => card.Card.Id == _lastCard);
        _lastState = state;
        return best;
    }

    /// <summary>双方看得见的状态：英雄、战场、手牌和牌库的张数、法力。墓地和搁置区不算，牌打出后进墓地本身就是变化。</summary>
    private static string Seen(Controller player)
    {
        var game = player.Game;
        var text = new System.Text.StringBuilder();
        foreach (var side in new[] { game.Player1, game.Player2 })
        {
            text.Append(side.Hero.Health).Append(':').Append(side.Hero.Damage).Append(':').Append(side.Hero.Armor)
                .Append(':').Append(side.UsedMana).Append(':').Append(side.TemporaryMana).Append(':').Append(side.HandZone.Count)
                .Append(':').Append(side.DeckZone.Count).Append(':').Append(side.SecretZone.Count).Append(' ');
            foreach (var minion in side.BoardZone)
                text.Append(minion.Id).Append('/').Append(minion.AttackDamage).Append('/').Append(minion.Health)
                    .Append('/').Append(minion.Damage).Append(minion.HasTaunt ? "t" : "").Append(minion.IsFrozen ? "f" : "").Append(' ');
            text.Append("| ");
        }
        return text.ToString();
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
                return task.Source != null && (_idle.Contains(task.Source.Card.Id)
                        || _repeated.TryGetValue(task.Source.Card.Id, out int times) && times >= RepeatablePlays)
                    ? -500 : 10 + (task.Source?.Cost ?? 0);
            case PlayerTaskType.HERO_POWER:
                return player.HandZone.IsFull ? -1 : 6;
            case PlayerTaskType.MINION_ATTACK:
            case PlayerTaskType.HERO_ATTACK:
                return Attack(player, task);
            case PlayerTaskType.END_TURN:
                return 0;
            default:
                return 9;   // 地标、随从身上的可激活效果、交易、备战、泰坦技能（一个技能一局只用一次，不会空转到上限）、
                            // 星舰发射（一艘要等一张配件死去才再给，5 费召一个随从，也不是空转动作）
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
