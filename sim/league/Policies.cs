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

/// <summary>建策略时要的额外几样：网络策略和 mcts 都要的模型文件、网络策略的采样温度；MCTS 的模拟次数。别的策略不看。</summary>
public sealed class PolicySettings
{
    public string Model { get; init; }
    public double Temperature { get; init; }
    /// <summary>MCTS 每次决策的模拟次数；0 或未设时用默认 64。</summary>
    public int MctsSimulations { get; init; }
    /// <summary>MCTS 一波攒多少个叶子交一次评估；0 或未设时用默认 32（GPU 批 32 起划算；1 = 逐叶）。</summary>
    public int MctsWave { get; init; }
}

/// <summary>
/// 按名字建一个策略。命令行和 proof 都从这里建；种子只决定它的随机部分。
/// greedy、random 是不懂牌的；line-boarlock 是野猪术的线策略（老师），line-boarlock-v2 是它的重制版（v1 金丝雀不动，历史数字可比）；neural 读一个 ONNX 模型文件，要 <see cref="PolicySettings.Model"/>；
/// mcts 是「网络先验 + 价值截断」的蒙卡树搜索（默认 64 次模拟，叶子的先验和价值问这个模型），也要 <see cref="PolicySettings.Model"/>。
/// </summary>
public static class Policies
{
    public static IPolicy Create(string kind, int seed, PolicySettings settings = null) => kind switch
    {
        "random" => new RandomPolicy(seed),
        "greedy" => new GreedyPolicy(seed),
        "line-boarlock" => new BoarlockLinePolicy(new GreedyPolicy(seed)),
        "line-boarlock-v2" => new BoarlockLinePolicyV2(new GreedyPolicy(seed)),
        "line-miracle-druid" => new MiracleDruidLinePolicy(new GreedyPolicy(seed)),
        "line-illusionist-rogue" => new IllusionistRogueLinePolicy(new GreedyPolicy(seed)),
        "line-cthun-priest" => new CThunPriestLinePolicy(new GreedyPolicy(seed)),
        "line-miracle-rogue" => new MiracleRogueLinePolicy(new GreedyPolicy(seed)),
        "line-seedlock" => new SeedlockLinePolicy(new GreedyPolicy(seed)),
        "line-highlander-dh" => new HighlanderDhLinePolicy(new GreedyPolicy(seed)),
        "line-blood-dk" => new BloodDkLinePolicy(new GreedyPolicy(seed)),
        "neural" => new NeuralPolicy(Model(kind, settings), seed, settings?.Temperature ?? 0),
        "mcts" => new MctsPolicy(new OnnxEvaluator(Model(kind, settings)), seed,
            settings?.MctsSimulations > 0 ? settings.MctsSimulations : 64)
        {
            WaveSize = settings?.MctsWave > 0 ? settings.MctsWave : 32,
        },
        _ => throw new ArgumentException("unknown policy '" + kind + "'; use greedy, random, line-boarlock, line-boarlock-v2, line-miracle-druid, line-illusionist-rogue, line-cthun-priest, line-miracle-rogue, line-seedlock, line-highlander-dh, line-blood-dk, neural or mcts", nameof(kind))
    };

    /// <summary>neural 和 mcts 都吃模型文件：没给（--model）就在建策略的地方抛，别等到评估器装载才报。</summary>
    private static string Model(string kind, PolicySettings settings)
    {
        string model = settings?.Model;
        if (string.IsNullOrEmpty(model))
            throw new ArgumentException($"the {kind} policy needs a model file (--model)", nameof(settings));
        return model;
    }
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
/// （实测：AV_285 连打了三百多次）。
/// 回手的牌：打出去又回到手里的牌（无穷香蕉）每打一次目标都变大一点，空转保护拦不住它，它不花法力时也停不下来
/// （实测：整张矩阵，第 25 回合同一个动作三十次）。一回合里最多打 <see cref="RepeatablePlays"/> 次，之后当它空闲。
/// 循环保护：一回合里到过的局面又回来了（按卡牌和数值认，不按实体号：死了又生出一张新的，样子不变），
/// 说明从上一次到这里什么都没推进，上一次做的那个动作这一回合里不再做（实测：假面狂欢者撞恐龙统领，
/// 两边死了各自又生出一张新的，统领还是满血，同一个攻击三十次，对局没打完）。
/// </summary>
public sealed class GreedyPolicy : IPolicy
{
    /// <summary>一回合里一张打出去又回到手里的牌最多打几次。</summary>
    public const int RepeatablePlays = 3;

    private readonly Random _random;
    private readonly HashSet<string> _idle = new HashSet<string>();   // 这一回合里打出后什么都没变的牌，和转了一圈的动作
    private readonly Dictionary<string, int> _repeated = new Dictionary<string, int>();   // 这一回合里回手的牌打了几次
    private readonly Dictionary<(int Seat, string Action), int> _emptyDeckPlays = new();
    private readonly HashSet<string> _shapes = new HashSet<string>();   // 这一回合里到过的局面
    private Game _lastGame;
    private int _turn = -1;
    private Controller _lastPlayer;
    private string _lastCard, _lastState, _lastAct;
    private int _lastCopies;   // 上一次出牌前出牌的人手里同名的牌有几张
    public string Name => "greedy";

    public GreedyPolicy(int seed) => _random = new Random(seed);

    public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
    {
        string state = Seen(player);
        if (!ReferenceEquals(game, _lastGame) || game.Turn != _turn)
        {
            if (!ReferenceEquals(game, _lastGame)) _emptyDeckPlays.Clear();
            _lastGame = game; _turn = game.Turn;
            _idle.Clear(); _repeated.Clear(); _lastCard = null; _shapes.Clear(); _lastAct = null;
        }
        else if (_lastCard != null && ReferenceEquals(player, _lastPlayer))
        {
            if (state == _lastState)
                _idle.Add(_lastCard);          // 上一次出的那张牌没有留下任何看得见的变化
            else if (player.HandZone.Count(card => card.Card.Id == _lastCard) >= _lastCopies)
                _repeated[_lastCard] = (_repeated.TryGetValue(_lastCard, out int times) ? times : 0) + 1;   // 打出去又回到手里
        }
        // 这一回合里到过的局面又回来了：上一次做的动作记进空转。回答选择不算动作（它记的是开出这个选择的那个动作）。
        string shape = Shape(player);
        if (!_shapes.Add(shape) && _lastAct != null && ReferenceEquals(player, _lastPlayer))
            _idle.Add(_lastAct);

        // 双方牌库见底时，洗回对手牌库的法术可以隔回合无限循环。只看公开状态和己方手牌。
        bool empty = player.DeckZone.Count == 0 && player.Opponent.DeckZone.Count == 0
            && player.BoardZone.Count == 0 && player.Opponent.BoardZone.Count == 0
            && player.HandZone.Count == 1 && player.Opponent.HandZone.Count == 0;
        PlayerTask best = null;
        double bestScore = double.NegativeInfinity;
        foreach (var task in legal)
        {
            if (empty && task is PlayCardTask && _emptyDeckPlays.TryGetValue(
                    (player.PlayerId, Runner.Key(task, game)), out int count) && count >= RepeatablePlays)
                continue;
            double score = Score(player, task);
            if (score > bestScore)
            {
                bestScore = score;
                best = task;
            }
        }
        if (empty && best is PlayCardTask)
        {
            var key = (player.PlayerId, Runner.Key(best, game));
            _emptyDeckPlays[key] = _emptyDeckPlays.GetValueOrDefault(key) + 1;
        }
        _lastPlayer = player;
        _lastCard = best != null && best.PlayerTaskType == PlayerTaskType.PLAY_CARD ? best.Source?.Card.Id : null;
        _lastCopies = _lastCard == null ? 0 : player.HandZone.Count(card => card.Card.Id == _lastCard);
        _lastState = state;
        if (best != null && best.PlayerTaskType != PlayerTaskType.CHOOSE) _lastAct = Act(best);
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

    /// <summary>循环保护认的局面：范围同 <see cref="Seen"/>，但随从按卡牌 ID、位置、数值、这回合攻击过几次、圣盾认，不按实体号；
    /// 自己手牌里的牌按卡牌 ID 认（对面手牌的内容它看不见，只数张数）。武器耐久和英雄这回合攻击过几次也算。</summary>
    private static string Shape(Controller player)
    {
        var game = player.Game;
        var text = new System.Text.StringBuilder();
        foreach (var side in new[] { game.Player1, game.Player2 })
        {
            text.Append(side.Hero.Health).Append(':').Append(side.Hero.Damage).Append(':').Append(side.Hero.Armor)
                .Append(':').Append(side.Hero.AttackDamage).Append(':').Append(side.Hero.NumAttacksThisTurn)
                .Append(':').Append(side.Hero.Weapon?.Durability ?? 0)
                .Append(':').Append(side.UsedMana).Append(':').Append(side.TemporaryMana).Append(':').Append(side.BaseMana)
                .Append(':').Append(side.HandZone.Count).Append(':').Append(side.DeckZone.Count).Append(':').Append(side.SecretZone.Count).Append(' ');
            foreach (var minion in side.BoardZone)
                text.Append(minion.Card.Id).Append('/').Append(minion.AttackDamage).Append('/').Append(minion.Health)
                    .Append('/').Append(minion.Damage).Append('/').Append(minion.NumAttacksThisTurn)
                    .Append(minion.HasTaunt ? "t" : "").Append(minion.IsFrozen ? "f" : "").Append(minion.HasDivineShield ? "s" : "").Append(' ');
            if (ReferenceEquals(side, player))
                text.Append('[').Append(string.Join(",", side.HandZone.Select(card => card.Card.Id).OrderBy(id => id, StringComparer.Ordinal))).Append("] ");
            text.Append("| ");
        }
        return text.ToString();
    }

    /// <summary>一个动作的身份：出牌是卡牌 ID（空转保护照旧按牌认），攻击是「哪张牌打谁」，其余带牌的动作是种类加卡牌；
    /// 选择、结束回合、投降不记。</summary>
    private static string Act(PlayerTask task)
    {
        string target = task.Target is Minion minion ? minion.Card.Id : "hero";
        switch (task.PlayerTaskType)
        {
            case PlayerTaskType.PLAY_CARD: return task.Source?.Card.Id;
            case PlayerTaskType.MINION_ATTACK: return $"attack:{task.Source?.Card.Id}:{target}";
            case PlayerTaskType.HERO_ATTACK: return $"attack:hero:{target}";
            case PlayerTaskType.HERO_POWER: return "power";
            case PlayerTaskType.CHOOSE:
            case PlayerTaskType.END_TURN:
            case PlayerTaskType.CONCEDE: return null;
            default: return $"{task.PlayerTaskType}:{task.Source?.Card.Id}";
        }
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
                return _idle.Contains(Act(task)) ? -500 : player.HandZone.IsFull ? -1 : 6;
            case PlayerTaskType.MINION_ATTACK:
            case PlayerTaskType.HERO_ATTACK:
                return _idle.Contains(Act(task)) ? -500 : Attack(player, task);
            case PlayerTaskType.END_TURN:
                return 0;
            default:
                return _idle.Contains(Act(task)) ? -500 : 9;   // 地标、随从身上的可激活效果、交易、备战、泰坦技能、星舰发射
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
