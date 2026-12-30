using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 一边打一边把对局写成回放记录。循环写法照 Runner.Play，决定一样只走 Runner.Legal / Runner.Act。
/// 记录里只有日志能看到的信息：卡牌 ID、区、位置，没有引擎实体号。
/// 一局必须用不洗牌的 GameSpec（Shuffled = false）：写记录和回放是两个游戏，随机数要同流才有同样的
/// 洗回牌库、随机发现，开局不洗牌两边都不发随机数，第一条岔路就不存在。
/// </summary>
public static class RecordedGame
{
    public const string SwapCardId = "TSC_908";     // 芬利：整手牌换牌库底
    public const string FrackingCardId = "WW_092";  // 压裂：看牌库底三张，选一张抽上来，其余销毁
    public const string CatalogCardId = "TLC_451";  // 诅咒阁楼：从牌库里发现一张，选中的从牌库中间抽走

    public static GameResult Play(GameSpec spec, IPolicy policy1, IPolicy policy2, out ReplayRecord record, bool check = false)
    {
        if (spec.Shuffled)
            throw new ArgumentException("a recorded game must not shuffle its decks", nameof(spec));
        var recorder = new Recorder(Runner.NewGame(spec), spec, check);
        record = recorder.Record;
        GameResult result = recorder.Run(policy1, policy2);
        return result;
    }

    /// <summary>在一局摆好的对局上照 <see cref="Play"/> 的写法记一步（做出这个动作并记下它），返回这一步。proof 用它钉记录器的单条规则。</summary>
    public static StepInfo RecordStep(Game game, PlayerTask task)
    {
        var recorder = new Recorder(game, null, false);
        recorder.RecordStep(task, Runner.Legal(game));
        return recorder.Record.Steps[0];
    }

    /// <summary>一个正在写的对局：一局的一切中间状态都挂在这上面。</summary>
    private sealed class Recorder
    {
        private readonly Game _game;
        private readonly GameSpec _spec;
        private readonly bool _check;
        internal readonly ReplayRecord Record;

        internal Recorder(Game game, GameSpec spec, bool check)
        {
            _game = game;
            _spec = spec;
            _check = check;
            Record = new ReplayRecord {
                FormatField = ReplayRecord.Format,
                Source = new SourceInfo { Session = "solostone", Game = spec == null ? 0 : (int)spec.Seed, Start = "1" },
                FirstPlayer = spec?.FirstPlayer ?? 1,
                LocalPlayer = 1,
                // 牌表进记录（spec null 是 proof 单步的局，没有牌表可带）：重演方照单建牌，同种子同顺序重演是确定性的。
                Decks = spec == null ? null : new Dictionary<string, DeckInfo>
                {
                    ["1"] = new() { Cards = spec.Deck1.Cards.Select(card => card.Id).ToList(), Sideboards = spec.Deck1.Sideboards.Count == 0 ? null : spec.Deck1.Sideboards.ToDictionary(pair => pair.Key, pair => pair.Value) },
                    ["2"] = new() { Cards = spec.Deck2.Cards.Select(card => card.Id).ToList(), Sideboards = spec.Deck2.Sideboards.Count == 0 ? null : spec.Deck2.Sideboards.ToDictionary(pair => pair.Key, pair => pair.Value) }
                },
                Players = new Dictionary<string, PlayerInfo>
                {
                    ["1"] = new() { Hero = game.Player1.Hero.Card.Id, Power = game.Player1.Hero.HeroPower?.Card.Id, Local = true },
                    ["2"] = new() { Hero = game.Player2.Hero.Card.Id, Power = game.Player2.Hero.HeroPower?.Card.Id, Local = false }
                },
                Mulligan = new Dictionary<string, MulliganInfo>
                {
                    ["1"] = new() { Opening = HandIds(game.Player1), Keep = new List<string>(), Draws = new List<DrawEntry>() },
                    ["2"] = new() { Opening = HandIds(game.Player2), Keep = new List<string>(), Draws = new List<DrawEntry>() }
                },
                Steps = new List<StepInfo>(),
                SkippedLines = 0
            };
        }

        internal GameResult Run(IPolicy policy1, IPolicy policy2)
        {
            int step = 0, turnStart = 0, turn = _game.Turn;
            string stalled = null;
            var blanks = new SortedSet<string>(StringComparer.Ordinal);
            int blankPlays = 0;
            try
            {
                while (_game.State != State.COMPLETE)
                {
                    if (_game.Turn > Runner.MaxTurns) { stalled = $"turn {_game.Turn} exceeds {Runner.MaxTurns}"; break; }
                    if (step >= Runner.MaxActions) { stalled = $"more than {Runner.MaxActions} actions"; break; }
                    if (_game.Turn != turn) { turn = _game.Turn; turnStart = step; }
                    else if (step - turnStart > Runner.MaxActionsPerTurn) { stalled = $"turn {_game.Turn} took more than {Runner.MaxActionsPerTurn} actions"; break; }

                    var legal = Runner.Legal(_game);
                    if (legal.Count == 0) { stalled = $"no legal action at step {step}, turn {_game.Turn}"; break; }
                    Controller actor = legal[0].Controller;
                    PlayerTask task = (actor == _game.Player1 ? policy1 : policy2).Choose(_game, actor, legal);
                    if (task == null || !legal.Contains(task)) { stalled = $"the policy named an action that is not legal at step {step}"; break; }

                    if (task is ChooseTask keep && actor.Choice?.ChoiceType == ChoiceType.MULLIGAN)
                    {
                        AnswerMulligan(keep);
                        continue;
                    }
                    if (_check)
                    {
                        var problems = Invariants.Check(_game);
                        if (problems.Count != 0) throw new InvalidOperationException($"before step {step + 1}: {string.Join("; ", problems)}");
                    }
                    step++;
                    // 白板记一笔，run 汇总点名（和 Runner.Play 同一条判定）。
                    string blank = Runner.BlankId(task);
                    RecordStep(task, legal);
                    if (blank != null) { blanks.Add(blank); blankPlays++; }
                }
            }
            catch (Exception error)
            {
                Finish(stalled);
                return new GameResult { Crashed = true, Turns = _game.Turn, Actions = step, BlankCards = blanks, BlankPlays = blankPlays,
                    Error = $"{error.GetType().Name}: {error.Message}" };
            }
            Finish(stalled);
            bool finished = _game.State == State.COMPLETE;
            return new GameResult {
                Finished = finished, Turns = _game.Turn, Actions = step,
                BlankCards = blanks, BlankPlays = blankPlays,
                Winner = _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0,
                Tied = finished && _game.Player1.PlayState == PlayState.TIED,
                Hero1Health = _game.Player1.Hero.Health, Hero2Health = _game.Player2.Hero.Health,
                Error = stalled
            };
        }

        private void Finish(string stalled)
        {
            Record.Final = ReplayCapture.CaptureState(_game);
            int winner = _game.Player1.PlayState == PlayState.WON ? 1 : _game.Player2.PlayState == PlayState.WON ? 2 : 0;
            Record.Result = new ResultInfo { Winner = stalled == null ? winner : 0 };
        }

        private int NumberOf(Controller player) => player == _game.Player1 ? 1 : 2;

        private List<string> HandIds(Controller player) => player.HandZone.Select(card => card.Card.Id).ToList();

        // 换牌不是步骤：记 keep，换上来的抽牌记进那方的 draws。两份 mulligan 都答完的那个 Act 里
        // 引擎自己跑 MainBegin，先手回合开始抽的那张也落在这个 Act 里——换上来的牌占的是被换走那几张
        // 的位置，回合开始抽的那张排在手牌最右，所以在先手的 entered 里认得出：回答方是先手时
        // entered 的最后一张是回合抽牌，先手不是回答方时 entered 整个就是回合抽牌。
        private void AnswerMulligan(ChooseTask keepTask)
        {
            int answeredNum = NumberOf(keepTask.Controller);
            var handsBefore = HandEntities();
            bool accepted = Runner.Act(_game, keepTask);
            if (!accepted) throw new InvalidOperationException("the engine rejected a mulligan answer");

            Record.MulliganOf(answeredNum).Keep = keepTask.Choices
                .Select(id => _game.IdEntityDic[id].Card.Id)
                .Where(id => !ReplayCapture.SameCard(id, ReplayCapture.EngineCoinId))
                .ToList();
            bool bothDone = _game.Player1.MulliganState == Mulligan.DONE && _game.Player2.MulliganState == Mulligan.DONE;
            foreach (int player in new[] { 1, 2 })
            {
                var entered = EnteredHand(player, handsBefore[player]);
                if (entered.Count == 0) continue;
                var target = Record.MulliganOf(player).Draws;
                if (bothDone && player == _spec.FirstPlayer && player == answeredNum)
                {
                    // 这个 Act 里先手（也就是回答方）新进的牌 = 换牌替换 + 回合开始抽的那张。
                    // 回合抽的牌进手最晚，排在 entered 最后。
                    string turnDraw = entered[^1].Card.Id;
                    entered.RemoveAt(entered.Count - 1);
                    foreach (var card in entered) target.Add(new DrawEntry(player, card.Card.Id));
                    target.Add(new DrawEntry(player, turnDraw));
                }
                else
                {
                    // 上一轮已答完的先手：这里新进的就是回合开始抽的那张；或者还没轮到 MainBegin，
                    // 新进的是回答方的换牌替换。
                    foreach (var card in entered) target.Add(new DrawEntry(player, card.Card.Id));
                }
            }
        }

        // 一个决定 = 记录里的一个步骤。state/legal 记执行之前，draws 和 deck_bottom 靠执行前后
        // 的手牌、牌库差算出来。
        internal void RecordStep(PlayerTask task, IReadOnlyList<PlayerTask> legal)
        {
            var handsBefore = HandEntities();
            var decksBefore = DeckEntities();
            var deckCardsBefore = DeckCardIds();
            string playedId = task.Source?.Card.Id
                ?? (task is HeroAttackTask ? task.Controller.Hero.Card.Id : null);
            // 压裂打出的那一步记 deck_bottom：选项就是牌库底的原实体（选择挂着时它们不动，
            // 执行前后读同一份）。照 RECORD FORMAT 记的是选择提供出来的次序，也就是引擎 DeckZone.Take(3)
            // 的次序：最底下的排在最前。库空时压裂不开选择，就不记。
            List<string> frackingOffers = playedId == FrackingCardId ? BottomOffers(NumberOf(task.Controller), 3) : null;
            // 回答压裂选择的那一步：选中的那张实体（它从牌库底进手，要标 bottom；炉底燃料被销毁
            // 抽的两张是普通顶抽）。
            int frackingPickEntity = task is ChooseTask && PendingChoiceSourceId() == FrackingCardId
                ? ((ChooseTask)task).Choices[0]
                : -1;
            // 这一步挂着的压裂选项（实体号）：没选中的会被销毁。其中「抽到即召唤」的牌（下面 boardDraws 那一段）
            // 离开的是牌库底那一段，要标 bottom，重演方才不会去牌库顶找它（2026-12-14，league-replay 种子 102：
            // 候选是 [液力压裂, 小鬼]，重演方报 p2 的牌库里没有填充卡可换成小鬼）。
            HashSet<int> frackingOfferEntities = frackingPickEntity != -1 ? PendingChoiceEntities() : null;
            // 一般选择里选中的那个实体：它要是这一步里从牌库进的手牌，就是从牌库中间挑走的（诅咒阁楼、
            // 时光之潮这类从牌库里发现），照 RECORD FORMAT 标 "deck"。这类选择的选项是替身（真身在牌库里），
            // 顺着替身的 BoundEntity 链接找回真身；压裂那类的选项本来就是原实体，没有链接。
            int pickedEntity = -1;
            if (task is ChooseTask picked && picked.Choices.Count != 0)
            {
                int bound = _game.IdEntityDic[picked.Choices[0]][DiscoverRealRules.BoundEntity];
                pickedEntity = bound != 0 && _game.IdEntityDic.ContainsKey(bound) ? bound : picked.Choices[0];
            }

            var step = new StepInfo {
                Actor = NumberOf(task.Controller),
                Kind = task switch
                {
                    EndTurnTask => "end_turn",
                    ChooseTask => "choice",
                    _ => "option"
                },
                // 和日志写的记录一样：出牌、攻击、用英雄技能那一下的动作块是哪一类；交易、激活没有块。
                Block = task switch
                {
                    PlayCardTask => "PLAY",
                    MinionAttackTask or HeroAttackTask => "ATTACK",
                    HeroPowerTask => "POWER",
                    _ => null
                },
                Source = SourceRef(task),
                Target = EntityRefOf(task.ActionTarget),
                // 摆的位置照日志的 selectedPosition：战场从左数第几个（1 起）。引擎的 ZonePosition 从 0 数。
                Position = task is PlayCardTask play && play.Source is (Minion or BoardObject) ? play.ZonePosition + 1 : null,
                // 泰坦技能也写 pick（技能牌的卡牌 ID）：同一头泰坦有几个技能，重放要认得出是哪一个。
                // 星舰发射同样写 pick（船的卡牌 ID）。
                Pick = task is ChooseTask pick
                    ? new List<string> { _game.IdEntityDic[pick.Choices[0]].Card.Id }
                    : task is TitanTask titanUse ? new List<string> { titanUse.Ability.Id }
                    : task is LaunchStarshipTask launch ? new List<string> { launch.Ship.Id } : null,
                Legal = task is ChooseTask ? null : ReplayCapture.LegalSignature(legal),
                Draws = new List<DrawEntry>(),
                DeckBottom = null,
                Turn = _game.Turn,
                State = ReplayCapture.CaptureState(_game)
            };

            bool accepted = Runner.Act(_game, task);
            if (!accepted) throw new InvalidOperationException($"the engine rejected the chosen action: {task.PlayerTaskType}");
            if (_check)
            {
                var problems = Invariants.Check(_game);
                if (problems.Count != 0) throw new InvalidOperationException($"after step {Record.Steps.Count + 1}: {string.Join("; ", problems)}");
            }

            if (frackingOffers != null && PendingChoiceSourceId() == FrackingCardId)
                step.DeckBottom = new Dictionary<string, List<string>> { [step.Actor.ToString()] = frackingOffers };

            bool swap = playedId == SwapCardId;
            for (int player = 1; player <= 2; player++)
            {
                var entered = EnteredHand(player, handsBefore[player]);
                var deckSourced = new List<IPlayable>();
                foreach (var card in entered)
                {
                    if (!decksBefore[player].Contains(card.Id)) continue;   // 发现之类，不是从牌库来的
                    deckSourced.Add(card);
                    bool bottom = swap && player == step.Actor
                        || card.Id == frackingPickEntity && player == step.Actor;
                    bool fromDeck = card.Id == pickedEntity && player == step.Actor;
                    step.Draws.Add(new DrawEntry(player, card.Card.Id, bottom ? DrawEntry.Bottom : fromDeck ? DrawEntry.Deck : null));
                }
                if (swap && player == step.Actor && deckSourced.Count != 0)
                {
                    // 芬利换进来的就是牌库底那几张，手牌从左到右正好是这一段从上到下。
                    step.DeckBottom = new Dictionary<string, List<string>>
                    {
                        [player.ToString()] = deckSourced.Select(card => card.Card.Id).ToList()
                    };
                }
                // 抽到即召唤、不进手牌的牌（严厉判决的小鬼 CAP_400t2t 这类 topdeck 触发）也算抽牌：
                // 本体被抽走后进旁区，上战场的是复本，按实体找不到，所以按牌库前后差的卡牌 ID 补记，
                // 对上战场上同名卡就记一条（小鬼被召唤到对手场上，两边的战场都查）。重演方把它们摆
                // 回那副牌库顶，引擎抽到时同样按 topdeck 召唤。它们占更早的抽牌深度，排在进手牌的
                // 抽牌之前。
                var deckAfter = player == 1 ? _game.Player1.DeckZone : _game.Player2.DeckZone;
                var departed = new Dictionary<string, int>();
                foreach (string id in deckCardsBefore[player]) departed[id] = departed.GetValueOrDefault(id) + 1;
                foreach (var card in deckAfter) departed[card.Card.Id] = departed.GetValueOrDefault(card.Card.Id) - 1;
                foreach (var card in deckSourced) departed[card.Card.Id] -= 1;
                var onBoard = new[] { _game.Player1.BoardZone, _game.Player2.BoardZone }
                    .SelectMany(zone => zone.Slots).ToList();
                var boardDraws = new List<DrawEntry>();
                var stillInDeck = new HashSet<int>(deckAfter.Select(card => card.Id));
                var boardRecorded = new HashSet<string>();
                foreach (var pair in departed.Where(pair => pair.Value > 0))
                {
                    int recorded = Math.Min(pair.Value, onBoard.Count(card => card.Card.Id == pair.Key));
                    // 压裂没选中的选项是从牌库底那一段离开的（被销毁）：其中几张就是这个卡牌 ID，就记几条 bottom。
                    int fromBottom = frackingOfferEntities == null ? 0 : Math.Min(recorded, decksBefore[player].Count(id =>
                        frackingOfferEntities.Contains(id) && !stillInDeck.Contains(id)
                        && _game.IdEntityDic.TryGetValue(id, out var gone) && gone.Card.Id == pair.Key));
                    for (int i = recorded - fromBottom; i > 0; i--) boardDraws.Add(new DrawEntry(player, pair.Key));
                    for (int i = fromBottom; i > 0; i--) boardDraws.Add(new DrawEntry(player, pair.Key, DrawEntry.Bottom));
                    if (recorded > 0) boardRecorded.Add(pair.Key);
                }
                // 牌库差分补录（2026-12-16，league-replay 种子 104）：「抽到即施放」的牌（堕落之血 TRL_541t）当步
                // 进手又当步施放（TopdeckTask：受 3 点伤害、补抽一张、洗两张副本），手牌的净差看不见它——引擎
                // 记录的重演在第一次抽到它时 diverge。离开的实体里：进手牌的（deckSourced）、压裂销毁的
                // （frackingOfferEntities）、按卡牌 ID 记过抽到即召唤的（boardRecorded）都跳过；带「抽到即施放」
                // 的记成普通抽牌——它们占更早的抽牌深度（堕落之血的补抽链：抽到 CB、CB 的补抽又抽到下一张、
                // 最后才轮到进手的那张），插在进手牌的抽牌之前；重演方摆上牌库顶后，引擎抽到时同样走 topdeck
                // 链。其余记 deck_out（重演方 TryDeckOuts 现成的补种路径）。
                var deckIdsAfter = new HashSet<int>(deckAfter.Select(card => card.Id));
                var transients = new List<DrawEntry>();
                var outs = new List<string>();
                foreach (int goneId in decksBefore[player])
                {
                    if (deckIdsAfter.Contains(goneId)) continue;
                    if (deckSourced.Any(card => card.Id == goneId)) continue;
                    if (frackingOfferEntities != null && frackingOfferEntities.Contains(goneId)) continue;
                    if (!_game.IdEntityDic.TryGetValue(goneId, out var gone)) continue;
                    if (gone.Power?.TopdeckTask != null || gone.Card[GameTag.CASTSWHENDRAWN] != 0)
                    {
                        if (!boardRecorded.Contains(gone.Card.Id)) transients.Add(new DrawEntry(player, gone.Card.Id));
                    }
                    else
                        outs.Add(gone.Card.Id);
                }
                step.Draws.InsertRange(0, transients);
                step.Draws.InsertRange(0, boardDraws);
                if (outs.Count != 0)
                {
                    step.DeckOut ??= new Dictionary<string, List<string>>();
                    step.DeckOut[player.ToString()] = outs;
                }
                // 洗进牌库底的牌（哈卡的堕落之血、严重判决的衍生物）不记：重演执行同一个动作，效果自己把它们
                // 加回来，摆段反而会抢在动作之前把牌库里根本还没有的位次摆出来（2026-12-16，seed 101 越界）。
            }
            Record.Steps.Add(step);
        }

        // 现在挂着的 GENERAL 选择的来源卡牌 ID；没有挂着的选择时是 null。
        private string PendingChoiceSourceId()
        {
            foreach (var player in new[] { _game.Player1, _game.Player2 })
                if (player.Choice is { ChoiceType: ChoiceType.GENERAL })
                {
                    var source = _game.IdEntityDic[player.Choice.SourceId];
                    return source.Card.Id;
                }
            return null;
        }

        // 现在挂着的 GENERAL 选择的选项（实体号）；没有挂着的选择时是 null。
        private HashSet<int> PendingChoiceEntities()
        {
            foreach (var player in new[] { _game.Player1, _game.Player2 })
                if (player.Choice is { ChoiceType: ChoiceType.GENERAL })
                    return new HashSet<int>(player.Choice.Choices);
            return null;
        }

        private Dictionary<int, List<int>> HandEntities() => new()
        {
            [1] = _game.Player1.HandZone.Select(card => card.Id).ToList(),
            [2] = _game.Player2.HandZone.Select(card => card.Id).ToList()
        };

        private Dictionary<int, HashSet<int>> DeckEntities() => new()
        {
            [1] = new HashSet<int>(_game.Player1.DeckZone.Select(card => card.Id)),
            [2] = new HashSet<int>(_game.Player2.DeckZone.Select(card => card.Id))
        };

        private Dictionary<int, List<string>> DeckCardIds() => new()
        {
            [1] = _game.Player1.DeckZone.Select(card => card.Card.Id).ToList(),
            [2] = _game.Player2.DeckZone.Select(card => card.Card.Id).ToList()
        };

        // 这一步里新进手牌的实体，按手牌从左到右。
        private List<IPlayable> EnteredHand(int player, List<int> before)
        {
            var hand = player == 1 ? _game.Player1.HandZone : _game.Player2.HandZone;
            var wasIn = new HashSet<int>(before);
            return hand.Where(card => !wasIn.Contains(card.Id)).ToList();
        }

        // 牌库底 n 张，从这一段的最上面到最底下（DeckZone 下标 0 是最底下那张）。
        private List<string> BottomSegment(int player, int n)
        {
            var deck = player == 1 ? _game.Player1.DeckZone : _game.Player2.DeckZone;
            int count = Math.Min(n, deck.Count);
            return Enumerable.Range(0, count).Select(i => deck[count - 1 - i].Card.Id).ToList();
        }

        // 牌库底 n 张照引擎开出来的选项次序（DeckZone.Take(3)）：下标 0 排最前。
        private List<string> BottomOffers(int player, int n)
        {
            var deck = player == 1 ? _game.Player1.DeckZone : _game.Player2.DeckZone;
            int count = Math.Min(n, deck.Count);
            return Enumerable.Range(0, count).Select(i => deck[i].Card.Id).ToList();
        }

        private EntityRef SourceRef(PlayerTask task)
        {
            if (task is HeroAttackTask) return EntityRefOf(task.Controller.Hero);
            // 发射星舰没有来源实体（等待发射的船不建实体）：造一条 STARSHIP 来源，重放按它认（ReplayPlayer 的同款分支）。
            if (task is LaunchStarshipTask launch)
                return new EntityRef { Player = NumberOf(launch.Controller), Zone = Zone.SETASIDE.ToString(),
                    Kind = "STARSHIP", Pos = 0, Card = launch.Ship.Id };
            var source = task.Source ?? (task is HeroPowerTask ? task.Controller.Hero.HeroPower : null);
            return EntityRefOf(source);
        }

        private EntityRef EntityRefOf(IPlayable entity)
        {
            if (entity == null) return null;
            return new EntityRef {
                Player = NumberOf(entity.Controller),
                Zone = entity.Zone?.Type.ToString() ?? Zone.SETASIDE.ToString(),
                Kind = entity.Card.Type.ToString(),
                // 手牌和战场从 1 数，英雄和英雄技能是 0（Playable.ZonePosition 是 0 基的）。
                Pos = entity is Hero or HeroPower ? 0 : entity.ZonePosition + 1,
                Card = entity.Card.Id
            };
        }
    }
}
