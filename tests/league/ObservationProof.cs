using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

// 局面编码（sim/league/Observation.cs，格式 3）：一个做决定的玩家看得见的一切编成整数行，给网络当输入、写进样本文件。
// 钉住：对手的暗牌（手牌、牌库、奥秘是哪一张）到不了输入里，连次序也到不了（格式 3 的两行资源、我的卡组行、
// 卡组画像都在这一个检查里；动作张量也在比对里——来源/目标的卡和 Relation/Side 不带暗牌）；每一个合法动作
// 引用的实体（来源、目标、选择的候选）都只落在做决定的人看得见的地方，真实的对局里每个决定都清点一遍；
// 每一行对得上局面；候选卡组行放到 8 行（不足补空，一个职业多于 8 个装载即报错）；
// 全局行的 2/3 是两边的场面攻击力、4/13 是两边的致死、8 是对方下一回合的法力预估（轮到对方才是现值）；
// 两行资源带护甲、疲劳、过载和尸体（对方的两格也编：wiki 的 Corpse 页核实过计数是公开的；不轮到的座位法力和过载按下一回合
// 开局写），我的资源行 10–15 是手牌的可打出性标量；关键字位拆成低 8 位（第 6 格）和高 8 位（实体行 13、计数行 12），
// 实体行第 7 格只留战术位；我的卡组行带原型序号、
// 牌数和单卡最多几张；卡组画像的 49 个数逐格钉死；计数行带卡牌内容（亡语牌 鬼灵爬行者 FP1_002 逐格对上卡表）、
// 上限 128 只是诊断；动作单独成张量（换牌是 0，上限 512 只是截断）。另外在真实的对局里每个决定都编一遍。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
// 牌：BE_017 恩佐斯，梦境之末（技能 BE_017t4 触发两次亡语）、GVG_076 自爆绵羊、SW_075 艾尔文野猪、UNG_830 残暴的恐龙统领，
// CS2_200 石拳食人魔、CS2_186 作战傀儡、CS2_231 小精灵、EX1_295 寒冰屏障、EX1_594 蒸发、FP1_002 鬼灵爬行者、OG_024 投火无面者
// （过载 2 的随从），CATA_484 冬泉雏龙、ULD_003 了不起的杰弗里斯（都在「XL HL Exodia Mage」的主牌表里）。
internal static class ObservationProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";
    private const string Nzoth = "BE_017", Mastery = "BE_017t4", Sheep = "GVG_076", Boar = "SW_075", Dinomancer = "UNG_830";
    private const string Ogre = "CS2_200", Golem = "CS2_186", Wisp = "CS2_231", IceBlock = "EX1_295", Vaporize = "EX1_594";
    private const string Creeper = "FP1_002", Faceless = "OG_024";
    private const string Whelp = "CATA_484", Jeff = "ULD_003";
    private const string Fracking = "WW_092";
    private const string ExodiaMage = "XL HL Exodia Mage", Seedlock = "XL Seedlock";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // 打一张牌并像玩家一样答完挂起的决定（每个都选 MechanicProof.Answer 挑的那一项）：
    // 战吼开出选择或发现续接的牌，打完不是直接落定，要等答案。
    private static void PlayAndAnswer(Game game, Controller player, string id)
    {
        IPlayable held = player.HandZone.First(card => card.Card.Id == id);
        Check(game.Process(PlayCardTask.Any(player, held)), "playing " + id + " is accepted");
        while (game.GetPendingDecisions().Any(d => d.ControllerId == player.Id && d.Kind != DecisionKind.Options))
            MechanicProof.Answer(game, player);
    }

    // 动作抛了异常算真（Archetypes.Load 对超候选的原型数）。
    private static bool Throws(Action action)
    {
        try { action(); return false; }
        catch (Exception) { return true; }
    }

    // 固定块里各段的行号：全局 0、两行资源 1–2、六行英雄 3–8、我的卡组 9、候选卡组 10–17（spec 第 1 节的行次序）。
    private static int CandidateRow(int index) => Observation.FixedRows - Observation.MaxCandidates + index;
    private static int OwnDeckRow => Observation.FixedRows - Observation.MaxCandidates - 1;

    [GroupProof("league-observation")]
    internal static void Run()
    {
        Archetypes.Load(DeckList.FindFile(MetaFile));
        HiddenCardsStayOut();
        RowsMatchTheState();
        GlobalRowTacticalSlots();
        ResourceRowsCarryPublicResources();
        CountsReflectThePublicCards();
        VersionDecksShowTheirExtras();
        MulliganCarriesCandidates();
        TheMetaRefusesMoreThanEight();
        OppClockFeature();
        OwnDeckRowNamesMyDeck();
        ProfileMatchesTheHandCount();
        CountRowsCarryCardContent();
        CountCapIsDiagnostic();
        ActionTensorMatchesTheOldRows();
        ChoiceRowsNameTheOptionAndItsSource();
        DiscoverCandidatesAreActionRows();
        TooManyActionsAreCut();
        (int decisions, int games, int unfinished) = RealGames();
        Check(decisions > 200, $"real games encoded enough decisions to mean something ({decisions})");
        Console.WriteLine($"PASS league observation: the opponent's hand, deck and secrets change nothing in the input, in content"
            + $" or in order, and neither does the order of my own deck; the action tensor is part of the comparison and no legal"
            + $" action names an entity the decider cannot see; every row matches the state; the global row sums each side's board"
            + $" attack, flags both lethals and projects the opponent's next-turn mana; the two resource rows carry"
            + $" armor, fatigue, overload and corpses on both sides (the side not on turn reads its next turn's opening), my row's"
            + $" slots 10-15 count the hand's playability, and the keyword bits split into a low byte and a high byte;"
            + $" the candidate deck rows hold up to eight of the opponent's class"
            + $" archetypes and count the public cards; my own deck row names its archetype, size and max copies; the deck profile's"
            + $" 49 numbers are pinned cell by cell; count rows carry the card's content and cap at 128 as a diagnostic; actions are"
            + $" their own tensor matching the old action rows; an Old God's ability choice and its target choice name the option and"
            + $" the card that asked; a Fracking Look-at's candidates are action rows, one per card and two rows for two copies;"
            + $" the opponent clock feature stays byte-for-byte off by default and, with SOLOSTONE_OPP_CLOCK=1, fills candidate"
            + $" rows' slots 6-11 with the catalog's curve values checked against a fresh catalog join;"
            + $" {decisions} decisions of {games} league games encoded ({unfinished} of those games did not finish)");
    }

    // 我这边两局一模一样：手牌、场面、牌库。对面（their 参数）是别的牌。
    private static Game Setup(string theirCard, string theirMinion, string theirSecret)
    {
        var mine = Enumerable.Repeat(Cards.FromId(Ogre), 30).ToList();
        var theirs = Enumerable.Repeat(Cards.FromId(theirCard), 30).ToList();
        var game = LeagueCardsProof.NewGame(true, mine, theirs);
        LeagueCardsProof.SetHand(game, game.Player1, Boar, Sheep, Dinomancer);
        LeagueCardsProof.SetHand(game, game.Player2, theirCard, theirCard, theirCard);
        LeagueCardsProof.Summon(game.Player1, Sheep);
        LeagueCardsProof.Summon(game.Player2, theirMinion);
        game.Player2.SecretZone.Add((Spell)Entity.FromCard(game.Player2, Cards.FromId(theirSecret)));
        return game;
    }

    // 把一个区域里的牌整个倒过来排：先全部摘掉，再倒着放回去（摘掉再放回去是 DeckScripting 的做法）。
    private static void Reverse<T>(Zone<T> zone) where T : class, IPlayable
    {
        List<T> all = zone.ToList();
        foreach (T card in all) zone.Remove(card);
        all.Reverse();
        foreach (T card in all) zone.Add(card);
    }

    private static int Index(IReadOnlyList<PlayerTask> legal, PlayerTask task)
    {
        for (int i = 0; i < legal.Count; i++)
            if (ReferenceEquals(legal[i], task)) return i;
        return -1;
    }

    private static void Same(Observation expected, Observation actual, string what)
    {
        byte[] left = expected.Bytes(), right = actual.Bytes();
        Check(left.Length == right.Length, what + ": the same number of rows (" + left.Length + " against " + right.Length + " bytes)");
        Check(left.SequenceEqual(right), what + ": the input differs");
        if (!left.SequenceEqual(right))
        {
            int row = Enumerable.Range(0, left.Length).First(i => left[i] != right[i]) / Observation.RowStride;
            Check(false, what + ": first differing row: " + expected.Describe(row) + "  against  " + actual.Describe(row));
        }
        // 动作张量也在「一字不差」的范围内：Bytes() 只接状态行，张量（ActionCard/ActionCard2/ActionNum——
        // 来源和目标的卡、Relation/Side 都在里面）单独比。对手的暗牌换掉，张量也必须一个数不变。
        Check(expected.ActionCount == actual.ActionCount,
            what + ": the same number of actions (" + expected.ActionCount + " against " + actual.ActionCount + ")");
        Check(expected.ActionCard.SequenceEqual(actual.ActionCard) && expected.ActionCard2.SequenceEqual(actual.ActionCard2)
                && expected.ActionNum.SequenceEqual(actual.ActionNum),
            what + ": the action tensor differs");
    }

    // 对面的手牌从石拳食人魔换成小精灵、牌库换成作战傀儡、奥秘从寒冰屏障换成蒸发：我的输入一个字节都不变。
    // 再把对面的手牌、牌库、奥秘和我的牌库倒过来排：还是不变。我自己的手牌倒过来排：变（手牌的位置是看得见的）。
    // 格式 3 新加的两行资源、我的卡组行和卡组画像全在 Bytes() 里——暗牌照旧进不来。法力给足，合法清单里带着
    // 打牌和技能：动作张量（来源/目标的卡、Relation/Side 都在里面）也在比对里，对面的暗牌换掉张量一个数不变；
    // 每个合法动作引用的实体都过一遍可见性清点（TasksCarryOnlyVisibleEntities）。
    private static void HiddenCardsStayOut()
    {
        Game a = Setup(Wisp, Ogre, IceBlock), b = Setup(Golem, Ogre, Vaporize);
        Check(a.Player2.HandZone.Count == 3 && a.Player2.DeckZone.Count == b.Player2.DeckZone.Count && a.Player2.SecretZone.Count == 1,
            "the opponent holds three cards, a deck and one secret in both games");
        MechanicProof.Mana(a.Player1, 10);
        MechanicProof.Mana(b.Player1, 10);
        var legal = Runner.Legal(a);
        Check(legal.Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                .Select(task => task.Source.Id).Distinct().Count() == 3 && legal.Count >= 5,
            "the hand-built turn offers the three plays (once per board position each) plus the hero power and end turn (got "
            + legal.Count + ")");
        Observation first = Observation.Build(a, a.Player1, legal);
        Observation other = Observation.Build(b, b.Player1, Runner.Legal(b));
        Same(first, other, "another opponent hand, deck and secret");
        Check(!first.Card.Concat(first.Card2).Concat(first.ActionCard).Concat(first.ActionCard2)
                .Any(card => card == CardIndex.Of(Wisp) || card == CardIndex.Of(Golem)
                    || card == CardIndex.Of(IceBlock) || card == CardIndex.Of(Vaporize)),
            "none of the opponent's hand cards, deck cards or secret is anywhere in the input, state rows or action tensor");
        TasksCarryOnlyVisibleEntities(a, a.Player1, legal);
        Reverse(a.Player2.DeckZone);
        Reverse(a.Player2.HandZone);
        Reverse(a.Player2.SecretZone);
        Reverse(a.Player1.DeckZone);
        Same(first, Observation.Build(a, a.Player1, Runner.Legal(a)), "the hidden zones reversed");
        Reverse(a.Player1.HandZone);
        Check(!first.Bytes().SequenceEqual(Observation.Build(a, a.Player1, Runner.Legal(a)).Bytes()), "my own hand order is in the input");
    }

    /// <summary>
    /// 「观测不含隐藏信息」的结构面：合法清单里的每个动作，引用的实体都得在做决定的人看得见的地方——
    /// 来源要么是自己的（手牌、英雄、技能、场上的自己的随从；交易、检视这类任务源都在自己手里），
    /// 目标要么在场上（随从），要么是英雄（两边的英雄永远公开；英雄实体不在 PLAY 区，按类型认）；
    /// 选择的候选（ChooseTask 的 Choices）要么是自己的（自己的手牌、自己的牌库——检视和暗礼当场把牌
    /// 摊给选的人，公开），要么在场上（看对方场面的选择器）。引擎的任务构造面（Controller.Options：
    /// 手牌任务、攻击、技能、泰坦、星舰、地标；选择面：发现、检视、暗礼、重演回溯、实体选择器）没有
    /// 任何一路把对手暗区实体摆进任务，这条断言把它钉住——哪天有卡牌或规则把暗牌摆进合法清单，
    /// 红的是这里。sink 给了就把违规收进清单（对局里的决定走这条路，走局循环会把断言异常吃成崩溃），
    /// 没给就地抛（局面级检查直接红）。
    /// </summary>
    private static void TasksCarryOnlyVisibleEntities(Game game, Controller me, IReadOnlyList<PlayerTask> legal,
        List<string> sink = null)
    {
        void Report(bool ok, string message)
        {
            if (ok) return;
            if (sink != null) sink.Add(message);
            else Check(false, message);
        }
        foreach (PlayerTask task in legal)
        {
            if (task.Source != null)
                Report(task.Source.Controller == me || task.Source.Zone?.Type == Zone.PLAY,
                    $"action source entity {task.Source.Id} ({task.Source.Card.Id}) is the decider's own or on the board");
            if (task.ActionTarget != null)
                Report(task.ActionTarget.Controller == me || task.ActionTarget is Hero || task.ActionTarget.Zone?.Type == Zone.PLAY,
                    $"action target entity {task.ActionTarget.Id} ({task.ActionTarget.Card.Id}) is the decider's own, a hero, or on the board");
            if (task is ChooseTask choose)
                foreach (int id in choose.Choices)
                {
                    IPlayable option = game.IdEntityDic.TryGetValue(id, out IPlayable found) ? found : null;
                    Report(option != null && (option.Controller == me || option.Zone?.Type == Zone.PLAY),
                        $"choice option entity {id} is the decider's own or on the board");
                }
        }
    }

    private static void RowsMatchTheState()
    {
        Game game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1, them = game.Player2;
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        Check(observation.Hand == 3 && observation.Mine == 1 && observation.Theirs == 1, "three hand rows and one minion on each side");
        Check(observation.Num1(0, 5) == 3 && observation.Num1(0, 10) == 3, "the global row counts both hands");
        Check(observation.Num1(0, 6) == me.DeckZone.Count && observation.Num1(0, 11) == them.DeckZone.Count, "the global row counts both decks");
        Check(observation.Num1(0, 7) == 0 && observation.Num1(0, 12) == 1, "the global row counts both secret zones");
        Check(observation.Num1(0, 1) == 1 && observation.Num1(0, 0) == game.Turn, "the global row holds the turn and that I am first");
        Check(observation.Kind(1) == Observation.KindMyResource && observation.Kind(2) == Observation.KindTheirResource
            && observation.Kind(OwnDeckRow) == Observation.KindOwnDeck, "the resource rows and the own-deck row have their kinds");
        var hand = me.HandZone.ToList();
        hand.Sort((x, y) => x.ZonePosition.CompareTo(y.ZonePosition));
        for (int row = 0; row < hand.Count; row++)
        {
            Check(observation.Card[Observation.FixedRows + row] == CardIndex.Of(hand[row].Card.Id) && observation.HandIds[row] == hand[row].Id,
                $"hand row {row} is {hand[row].Card.Id} from the left");
            Check(observation.Kind(Observation.FixedRows + row) == Observation.KindHand, $"hand row {row} has the hand kind");
        }
        Check(observation.Num1(Observation.FixedRows, 8) == hand[0].ZonePosition && observation.Num1(Observation.FixedRows, 14) == hand[0].Card.Cost,
            "a hand row holds its position and its printed cost");
        Check(observation.Card[Observation.FixedRows + observation.Hand] == CardIndex.Of(Sheep)
            && (observation.Num1(Observation.FixedRows + observation.Hand, 6) & 32) != 0,
            "my Explosive Sheep (GVG_076) is a minion row and carries its Deathrattle");
        Check(observation.Card[Observation.FixedRows + observation.Hand + observation.Mine] == CardIndex.Of(Ogre)
            && observation.Kind(Observation.FixedRows + observation.Hand + observation.Mine) == Observation.KindTheirMinion,
            "their Boulderfist Ogre (CS2_200) is their minion row");
        var counts = Enumerable.Range(observation.CountStart, observation.Counts).ToList();
        int In(int zone) => counts.Where(row => observation.Num1(row, 0) == zone).Sum(row => observation.Num1(row, 1));
        Check(In(Observation.ZoneMyDeck) == me.DeckZone.Count,
            $"my deck rows add up to the cards left in my deck ({In(Observation.ZoneMyDeck)} counted vs {me.DeckZone.Count} in zone;"
            + $" rows {string.Join(",", counts.Where(row => observation.Num1(row, 0) == Observation.ZoneMyDeck)
                .Select(row => observation.Card[row] + ":" + observation.Num1(row, 1)))})");
        Check(counts.All(row => observation.Kind(row) == Observation.KindCount)
                && counts.Select(row => (observation.Card[row], observation.Num1(row, 0))).Distinct().Count() == counts.Count,
            "count rows are one per card and zone");
        // 关键字位拆成两格：低 8 位在第 6 格（嘲讽、圣盾、潜行、亡语、战吼、奥秘），高 8 位在第 13 格（突袭到传说各右移 8）。
        // 低半位由上面炸羊的亡语 32 钉住；高半位用恩佐斯，梦境之末（BE_017）钉：官方行 mechanics 无战吼、elite=true，
        // 所以低半位全 0、高半位 16384 右移 8 是 64。SetHand 会把换出的牌塞回牌库，所以这一块放在计数段之后，
        // 别动 me.DeckZone 让上面的「牌库行合计」对不上。
        MechanicProof.SetHand(me, Nzoth);
        Observation split = Observation.Build(game, me, Runner.Legal(game));
        int nzoth = Array.IndexOf(split.HandIds, MechanicProof.InHand(me, Nzoth).Id);
        Check(nzoth >= 0 && split.Num1(Observation.FixedRows + nzoth, 6) == 0 && split.Num1(Observation.FixedRows + nzoth, 13) == 64,
            $"N'Zoth's hand row splits its keywords: no low-half keyword in slot 6 and elite 16384 >> 8 = 64 in slot 13"
            + $" ({split.Num1(Observation.FixedRows + nzoth, 6)}/{split.Num1(Observation.FixedRows + nzoth, 13)})");
        Check(split.Num1(Observation.FixedRows + nzoth, 14) == 15, "N'Zoth's hand row keeps its printed cost 15 in slot 14");
        Check(split.UnindexedCards == 0 && split.UnindexedIds.Count == 0, "a league card table indexes every card of this scenario");
        Check(observation.ActionCount == legal.Count, "one action per legal action in the tensor");
        Check(observation.Rows == observation.CountStart + observation.Counts, "the state rows end after the count block (actions are a tensor)");
        Check(observation.Kind(0) == Observation.KindGlobal && observation.Kind(3) == Observation.KindMyHero && observation.Kind(8) == Observation.KindTheirWeapon,
            "the fixed rows have their kinds");
        Check(observation.Card[3] == CardIndex.Of(me.Hero.Card.Id) && observation.Card[6] == CardIndex.Of(them.Hero.Card.Id), "the hero rows name both heroes");
        Check(observation.Num1(3, 3) == me.Hero.AttackDamage && observation.Num1(3, 4) == me.Hero.Health, "my hero row holds its attack and health");
        Check(observation.Num1(8, 0) == 0 && observation.Card[8] == Observation.None, "no weapon leaves an empty weapon row");

        // 候选卡组行：对方（法师）的原型占前三行，行次序同统计文件；身份在 Deck 里，占比在第一格。
        // 这一步还没人公开过牌：匹配和排除是 0，「未见」是整张牌表，后验就是归一化的先验
        // （换牌时连「未见」也是 0，见 MulliganCarriesCandidates）。多于 3 个原型时不足的行补空（Deck 为 -1、数全 0）。
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        Check(candidates.Count == 3, "the meta file has three Mage archetypes");
        double priorSum = candidates.Sum(entry => entry.Share);
        for (int i = 0; i < Observation.MaxCandidates; i++)
        {
            int row = CandidateRow(i);
            Check(observation.Kind(row) == Observation.KindCandidate, $"candidate row {row} has the candidate kind");
            Check(observation.Card[row] == Observation.None && observation.Card2[row] == Observation.None, "a candidate row names no card");
            if (i < candidates.Count)
            {
                Check(observation.Deck[row] == Archetypes.IndexOf(candidates[i].Name),
                    $"candidate row {i} names {candidates[i].Name} by its index in the file's order");
                Check(observation.Num1(row, 0) == candidates[i].Share, $"candidate row {i} holds the share in ten-thousandths");
                Check(observation.Num1(row, 1) == 0 && observation.Num1(row, 2) == 0, "no public card matches or excludes before any card was played");
                Check(observation.Num1(row, 3) == candidates[i].CardIds.Count,
                    $"candidate row {i} has not seen any card of its list, so the unseen count is the whole list");
                Check(observation.Num1(row, 4) == (int)Math.Round(candidates[i].Share / priorSum * 10000),
                    $"candidate row {i}'s posterior is its normalized prior while nothing is public");
                Check(Enumerable.Range(5, Observation.Width - 5).All(slot => observation.Num1(row, slot) == 0),
                    $"candidate row {i} keeps its remaining slots at zero");
            }
            else
            {
                Check(observation.Deck[row] == Observation.None, $"candidate row {i} is padding with no archetype beyond the file's three");
                Check(Enumerable.Range(0, Observation.Width).All(slot => observation.Num1(row, slot) == 0),
                    $"candidate row {i} pads with an all-zero row");
            }
        }
        Check(Archetypes.IndexOf(candidates[0].Name) < Archetypes.IndexOf(candidates[1].Name)
            && Archetypes.IndexOf(candidates[1].Name) < Archetypes.IndexOf(candidates[2].Name), "the candidate rows follow the file's order");

        // 激活计数行：对方随从段之后单独一行，装我自己这回合答过的场上选择数（这一局还没人答过）。
        int activation = observation.CountStart - Observation.ActivationRows;
        Check(observation.Kind(activation) == Observation.KindActivation && observation.Card[activation] == Observation.None
            && observation.Deck[activation] == Observation.None && observation.Num1(activation, 0) == me[AnsweredChoicesRules.AnsweredBoardChoices]
            && observation.Num1(activation, 0) == 0, "the activation row sits after their board and holds this turn's count");
    }

    // 全局行的战术格：2 我的场面攻击力、3 对方的、4 我能不能打死对方英雄、13 对方能不能打死我（Observation.BoardAttack /
    // Lethal），8 对方的法力（轮到对方是现值，否则是下一回合开局的预估）。攻击力只算能出手的随从（攻击 0、沉睡、冻结的不算，
    // 轮到它的那一边还要没用过），英雄带着武器再加武器的攻击；致死看对面有没有嘲讽，再看攻击力够不够英雄的生命加护甲。
    private static void GlobalRowTacticalSlots()
    {
        Game game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1, them = game.Player2;
        Minion sheep = me.BoardZone[0], ogre = them.BoardZone[0];
        sheep.IsExhausted = false;
        Check(sheep.AttackDamage == 1 && ogre.AttackDamage == 6, "the scenario has a 1-attack Sheep and a 6-attack Ogre");
        Observation observation = Observation.Build(game, me, Runner.Legal(game));
        Check(observation.Num1(0, 2) == 1 && observation.Num1(0, 3) == 6,
            $"the global row sums each side's board attack ({observation.Num1(0, 2)}/{observation.Num1(0, 3)})");
        Check(observation.Num1(0, 4) == 0 && observation.Num1(0, 13) == 0, "neither side reaches the opposing hero at full health");
        // 对面的食人魔用过了：轮到我这边看它，按下一回合计，照样 6。
        ogre.IsExhausted = true;
        Check(observation.Num1(0, 3) == 6 && Observation.Build(game, me, Runner.Legal(game)).Num1(0, 3) == 6,
            "the opponent's exhausted minion still counts for its next turn");
        sheep.IsFrozen = true;
        Check(Observation.Build(game, me, Runner.Legal(game)).Num1(0, 2) == 0, "a frozen minion adds no board attack");
        sheep.IsFrozen = false;
        sheep.IsExhausted = true;
        Check(Observation.Build(game, me, Runner.Legal(game)).Num1(0, 2) == 0, "on my own turn an exhausted minion adds no board attack");
        sheep.IsExhausted = false;
        sheep.AttackDamage = 0;
        Check(Observation.Build(game, me, Runner.Legal(game)).Num1(0, 2) == 0, "a 0-attack minion adds no board attack");
        sheep.AttackDamage = 1;

        // 致死：把对面英雄压到 1 血、我的英雄压到 6 血——4 和 13 都置位；护甲挡住就不够。
        MechanicProof.Damage(game, them.Hero, them.Hero.Health - 1);
        MechanicProof.Damage(game, me.Hero, me.Hero.Health - 6);
        observation = Observation.Build(game, me, Runner.Legal(game));
        Check(them.Hero.Health == 1 && me.Hero.Health == 6 && observation.Num1(0, 4) == 1 && observation.Num1(0, 13) == 1,
            $"both lethals flag at 1 and 6 health ({observation.Num1(0, 4)}/{observation.Num1(0, 13)})");
        MechanicProof.Armor(them, 1);
        Check(Observation.Build(game, me, Runner.Legal(game)).Num1(0, 4) == 0, "one armor keeps my 1 attack from being lethal");

        // 对方的法力格和对方的资源行：轮到我时对面还没有回合（0 水晶），写下一回合开局的 1、临时法力 0、已锁 0。
        Check(observation.Num1(0, 8) == 1 && observation.Num1(2, 5) == 0 && observation.Num1(2, 6) == 1 && observation.Num1(2, 7) == 0
            && observation.Num1(2, 3) == 0 && them.RemainingMana == 0,
            $"the opponent's mana is next turn's opening while I am on turn ({observation.Num1(0, 8)}, row {observation.Num1(2, 6)},"
            + $" live {them.RemainingMana})");
        // 对面 5 水晶欠 2 过载：下一回合开局 6 水晶锁 2 → 剩 4，欠的记在 2 和 3 两格。
        them.BaseMana = 5;
        them.OverloadOwed = 2;
        observation = Observation.Build(game, me, Runner.Legal(game));
        Check(observation.Num1(0, 8) == 4 && observation.Num1(2, 5) == 5 && observation.Num1(2, 6) == 4
            && observation.Num1(2, 3) == 2 && observation.Num1(2, 2) == 2,
            $"the owed overload locks at the opponent's next opening ({observation.Num1(0, 8)}, locked {observation.Num1(2, 3)})");
        // 轮到对面：法力格和资源行读现值（6 水晶锁 2 → 剩 4，欠的清掉）；我的资源行反过来按我的下一回合开局写。
        MechanicProof.EndTurn(me);
        Observation theirTurn = Observation.Build(game, me, Runner.Legal(game));
        Check(them.BaseMana == 6 && them.RemainingMana == 4 && theirTurn.Num1(0, 8) == 4 && theirTurn.Num1(2, 6) == 4
            && theirTurn.Num1(2, 3) == 2 && theirTurn.Num1(2, 2) == 0 && theirTurn.Num1(2, 7) == 0,
            $"on the opponent's turn its mana slots read the live values ({theirTurn.Num1(0, 8)}, row {theirTurn.Num1(2, 6)},"
            + $" live {them.RemainingMana})");
        Check(theirTurn.Num1(1, 6) == Math.Max(0, Math.Min(10, me.BaseMana + 1) - me.OverloadOwed) && theirTurn.Num1(1, 3) == me.OverloadOwed
            && theirTurn.Num1(1, 7) == 0 && theirTurn.Num1(1, 5) == me.BaseMana,
            "my resource row projects my next turn's opening while the opponent is on turn");
    }

    // 两行资源（种类 14、15）各 16 格：0 护甲，1 疲劳计数（已经疲劳过的次数，下一次疲劳是它加一——Actions/Draw.cs），
    // 2 欠的过载，3 已锁的过载，4 尸体，5 水晶数，6 剩余法力，7 临时法力，8 本局用掉的尸体，9 本局锁过的法力合计，
    // 对面那行 10–15 为 0，我这行 10–15 是手牌的可打出性（现在出得起的张数、费用不过水晶数的、贵过下一回合水晶数加一的、
    // 最贵、最便宜、引擎判可打出的张数；手牌空了全 0）。不轮到的座位 3、6、7 按下一回合开局写（6 是水晶数加一减欠的过载，
    // 3 是欠的过载，7 是 0）。对面那行只读公开的数（护甲、疲劳、过载、尸体都在对面头像下摆着，暗牌检查盯着这一段）。
    // 尸体的可见性按 wiki 的 Corpse 页核实过：死骑的计数随时可见，别的职业出了死骑牌才显示；
    // 总数等于对面公开的随从死亡数，两格都是公开信息，两边都编真值。尸体只在 GameConfig.EnableCorpses 上记
    // （默认是关的），这里自建对局打开。
    private static void ResourceRowsCarryPublicResources()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            // 尸体默认不记账（GameConfig.EnableCorpses 默认 false）；资源行的尸体两格只在这一开关开着时有值。
            EnableCorpses = true,
            FormatType = FormatType.FT_WILD, WildLeague = false,
            Player1HeroCard = Cards.FromId("HERO_11"), Player1HeroClass = CardClass.DEATHKNIGHT, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList() });
        game.StartGame();
        Controller me = game.Player1, them = game.Player2;
        Check(me.Hero.Card.Class == CardClass.DEATHKNIGHT, "the resource scenario runs on a death knight");
        int mineRow = 1, theirsRow = 2;
        Observation empty = Observation.Build(game, me, Array.Empty<PlayerTask>());
        Check(empty.Num1(mineRow, 4) == 0 && empty.Num1(mineRow, 1) == 0, "a fresh game has no corpses and no fatigue");

        // 先疲劳后加甲：护甲先吃伤害，倒过来就看不见那 1 点疲劳伤害了。
        foreach (var held in me.DeckZone.ToList()) me.DeckZone.Remove(held);
        Generic.Draw(me);
        Check(me.Hero.Fatigue == 1 && me.Hero.Health == me.Hero.BaseHealth - 1, "the first fatigue marks Fatigue 1 and hit the hero for 1 (Draw.cs)");
        MechanicProof.Armor(me, 10);
        MechanicProof.Mana(me, 10);
        MechanicProof.SetHand(me, Faceless);
        MechanicProof.Play(me, MechanicProof.InHand(me, Faceless));
        Check(me.OverloadOwed == 2, "the Flamewreathed Faceless (OG_024) owes two overload crystals");
        Minion victim = LeagueCardsProof.Summon(me, Sheep);
        MechanicProof.Damage(game, victim, 99);
        Check(me[GameTag.CORPSES] == 1 && me[GameTag.CORPSES_SPENT_THIS_GAME] == 0, "one friendly death grants one corpse (CorpseRules.RecordDeath)");

        Observation observation = Observation.Build(game, me, Runner.Legal(game));
        Check(observation.Num1(mineRow, 0) == 10, "my armor 10 sits in slot 0");
        Check(observation.Num1(mineRow, 1) == 1, "my fatigue counter 1 sits in slot 1");
        Check(observation.Num1(mineRow, 2) == 2, "the owed overload 2 sits in slot 2");
        Check(observation.Num1(mineRow, 3) == 0, "nothing locked yet, slot 3 is 0");
        Check(observation.Num1(mineRow, 4) == 1, "my one corpse sits in slot 4");
        Check(observation.Num1(mineRow, 5) == 10, "my ten crystals sit in slot 5");
        Check(observation.Num1(mineRow, 6) == 6, "six remaining mana after the 4-cost play sit in slot 6");
        Check(observation.Num1(mineRow, 7) == 0, "no temporary mana, slot 7 is 0");
        Check(observation.Num1(mineRow, 8) == 0, "no corpse spent this game, slot 8 is 0");
        // 过载合计在打出时就记（Generic.cs 的 ChangeOverload：OverloadOwed 和 OverloadThisGame 同一处加），
        // 不是回合末转换才记——打出投火无面者之后这里就是 2。
        Check(observation.Num1(mineRow, 9) == 2, "OverloadThisGame counts the two crystals at play time, not at the turn-end conversion, slot 9 is 2");
        Check(Enumerable.Range(10, 6).All(slot => observation.Num1(mineRow, slot) == 0), "an empty hand leaves my playability slots 10-15 at zero");
        Check(Enumerable.Range(10, 6).All(slot => observation.Num1(theirsRow, slot) == 0), "their resource row keeps slots 10-15 at zero");
        Check(observation.Num1(theirsRow, 0) == 0 && observation.Num1(theirsRow, 1) == 0 && observation.Num1(theirsRow, 2) == 0
            && observation.Num1(theirsRow, 3) == 0 && observation.Num1(theirsRow, 4) == 0 && observation.Num1(theirsRow, 8) == 0
            && observation.Num1(theirsRow, 9) == 0, "their armor, fatigue, overload and corpses read zero");
        // 轮到我时对面还没走过回合（0 水晶）：它的剩余法力不是上一回合的旧值 0，而是下一回合开局的 1（Observation.NextTurnMana），
        // 临时法力 0；水晶数照旧是它自己的。
        Check(observation.Num1(theirsRow, 5) == them.BaseMana && them.BaseMana == 0 && them.RemainingMana == 0
            && observation.Num1(theirsRow, 6) == 1 && observation.Num1(theirsRow, 7) == 0,
            $"their remaining mana is next turn's opening while they have not had a turn ({observation.Num1(theirsRow, 6)}, live {them.RemainingMana})");

        // 过锁在回合末结算（Game.MainEnd：欠的过载转成已锁、记进本局合计）：我的下一回合已锁 2、合计 2、欠 0，
        // 剩余法力被锁的 2 点压到 0；SetHand 把发到的牌放回了牌库，再抽干一次，回合开始的抽牌就再疲劳一次
        // （计数接着上一次往上加）。
        foreach (var held in me.DeckZone.ToList()) me.DeckZone.Remove(held);
        MechanicProof.EndTurn(me);
        MechanicProof.EndTurn(them);
        Observation next = Observation.Build(game, me, Runner.Legal(game));
        Check(next.Num1(mineRow, 2) == 0, "nothing is owed after it locked");
        Check(next.Num1(mineRow, 3) == 2, "the two owed crystals are locked on my next turn");
        Check(next.Num1(mineRow, 9) == 2, "OverloadThisGame recorded the two locked crystals");
        // 剩余法力 = 水晶数 − 已锁（场景里 Mana(me, 10) 把水晶顶到 10 且不回落，所以不写死绝对数，钉相对关系）。
        Check(next.Num1(mineRow, 6) == next.Num1(mineRow, 5) - next.Num1(mineRow, 3),
            "remaining mana is the crystals minus the locked ones");
        Check(next.Num1(mineRow, 1) == 2, "the empty deck fatigued again at the turn start: the counter is how many fatigues have happened");
        Check(next.Num1(theirsRow, 1) == 0, "their fatigue is still zero");

        // 我的资源行 10–15（手牌的可打出性）：3 水晶用掉 1（剩 2），手里小精灵 0 费、投火无面者 4 费、石拳食人魔 6 费——
        // 出得起的 1 张（小精灵），费用不过水晶数 3 的 1 张，贵过下一回合水晶数加一（4）的 1 张（食人魔），最贵 6、最便宜 0，
        // 引擎判可打出的 1 张（场上只有一只绵羊，没满；另两张法力不够）。下一回合开局预估：4 水晶（3 + 1，不欠过载）。
        MechanicProof.Mana(me, 3, used: 1);
        MechanicProof.SetHand(me, Wisp, Faceless, Ogre);
        Observation scalars = Observation.Build(game, me, Runner.Legal(game));
        Check(me.RemainingMana == 2 && scalars.Num1(mineRow, 6) == 2 && scalars.Num1(mineRow, 5) == 3,
            "the scalar scenario runs on 3 crystals with 1 used");
        Check(scalars.Num1(mineRow, 10) == 1 && scalars.Num1(mineRow, 11) == 1 && scalars.Num1(mineRow, 12) == 1,
            $"affordable 1, within the crystals 1, beyond next turn's crystals 1 ({scalars.Num1(mineRow, 10)}/"
            + $"{scalars.Num1(mineRow, 11)}/{scalars.Num1(mineRow, 12)})");
        Check(scalars.Num1(mineRow, 13) == 6 && scalars.Num1(mineRow, 14) == 0 && scalars.Num1(mineRow, 15) == 1,
            $"max cost 6, min cost 0, playable 1 ({scalars.Num1(mineRow, 13)}/{scalars.Num1(mineRow, 14)}/{scalars.Num1(mineRow, 15)})");
        Check(Enumerable.Range(10, 6).All(slot => scalars.Num1(theirsRow, slot) == 0), "their playability slots stay at zero in the scalar scenario");
    }

    // 候选行的数只认对方公开的牌（打过的牌和墓地）。对方的回合里打两张在「XL HL Exodia Mage」主牌表里的随从
    // （冬泉雏龙、了不起的杰弗里斯）和一张哪个法师候选都不在的石拳食人魔：匹配/排除/未见三格各行对得上，
    // 贝叶斯后验按先验和这几张牌的似然更新。
    private static void CountsReflectThePublicCards()
    {
        var game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1, them = game.Player2;
        MechanicProof.EndTurn(me);
        MechanicProof.Mana(them, 10);
        MechanicProof.SetHand(them, Whelp, Jeff, Ogre, "CS2_026");
        foreach (string id in new[] { Whelp, Jeff, Ogre }) PlayAndAnswer(game, them, id);
        Check(them.BoardZone.Count == 4, "the three played minions join the setup ogre on their board");
        // 一张打完就进墓地的法术：打牌历史和墓地里是同一实例，只能算一次证据（终审发现 1）。
        // 冰霜新星（CS2_026）：三份法师候选都带的经典无目标法术，冻结不影响任何断言。
        MechanicProof.Mana(them, 10);
        PlayAndAnswer(game, them, "CS2_026");
        Check(them.GraveyardZone.Any(dead => dead.Card.Id == "CS2_026"), "the resolved spell went to their graveyard");
        MechanicProof.EndTurn(them);
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        var played = new[] { Whelp, Jeff, Ogre, "CS2_026" };
        var union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds));
        Check(!union.Contains(Ogre), "the Boulderfist Ogre (CS2_200) is in no Mage candidate list");
        int RowOf(string archetype) => Enumerable.Range(CandidateRow(0), Observation.MaxCandidates)
            .First(row => observation.Deck[row] == Archetypes.IndexOf(archetype));
        for (int i = 0; i < candidates.Count; i++)
        {
            Archetypes.Entry entry = candidates[i];
            int match = played.Count(id => entry.Contains(id));
            int exclude = played.Count(id => union.Contains(id)) - match;
            int unseen = entry.CardIds.Count(id => !played.Contains(id));
            int row = RowOf(entry.Name);
            Check(observation.Num1(row, 1) == match && observation.Num1(row, 2) == exclude && observation.Num1(row, 3) == unseen,
                $"{entry.Name}: match {observation.Num1(row, 1)}=={match}, exclude {observation.Num1(row, 2)}=={exclude}, unseen {observation.Num1(row, 3)}=={unseen}");
        }
        int exodia = RowOf(ExodiaMage);
        Check(observation.Num1(exodia, 1) == 3 && observation.Num1(exodia, 2) == 0 && observation.Num1(exodia, 3) == candidates[0].CardIds.Count - 3,
            "the Exodia row matches its three public cards (two minions plus the resolved spell); the ogre is in no list and counts toward neither match nor exclusion");
        int lpg = RowOf("XL HL Lpg Mage");
        Check(observation.Num1(lpg, 1) >= 1, "XL HL Lpg Mage also runs Zephrys (ULD_003): the played cards discriminate among the candidates");
        // 贝叶斯后验：三行的后验加起来是 10000；没吃排除的原型不掉到先验之下，吃了排除的掉下去。
        double priorSum = candidates.Sum(entry => entry.Share);
        int total = Enumerable.Range(CandidateRow(0), Observation.MaxCandidates).Sum(row => observation.Num1(row, 4));
        Check(total >= 9999 && total <= 10001, "the three candidates' posteriors sum to one within a rounding step (in ten-thousandths): " + total);
        for (int i = 0; i < candidates.Count; i++)
        {
            int prior = (int)Math.Round(candidates[i].Share / priorSum * 10000);
            int posterior = observation.Num1(RowOf(candidates[i].Name), 4);
            if (played.Count(id => !candidates[i].Contains(id) && union.Contains(id)) > 0)
                Check(posterior < prior, $"{candidates[i].Name} took an exclusion, so its posterior dropped below the prior ({posterior} < {prior})");
            else
                Check(posterior >= prior, $"{candidates[i].Name} took no exclusion, so evidence did not hurt it ({posterior} >= {prior})");
        }
    }

    // 同一原型的版本牌表：这份统计文件里每个版本都是主牌表的子集（「别的版本和主牌表差几张」在这份数据里没有，
    // 「排除」对真原型不归零要等真实对局的牌表，设计也把「随机改对手几张牌」排在后面）。这里钉子集的情形：
    // 对方跑野猪术的一个真版本，打两张主牌表里、别的术士候选没有的随从——三行的数从同一份数据推出来逐行对上，
    // 野猪术行的排除是 0，别的候选把这几张全排除。
    private static void VersionDecksShowTheirExtras()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        IReadOnlyList<string> main = Archetypes.Table[Archetypes.IndexOf("Boarlock")].CardIds;
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(CardClass.WARLOCK);
        var union = new HashSet<string>(candidates.SelectMany(entry => entry.CardIds));
        DeckList version = decks.FirstOrDefault(deck => deck.Archetype == "Boarlock"
            && deck.Cards.All(card => card.Id != "ETC_080" && card.Id != "TOY_330"));
        Check(version != null, "the meta file has a Boarlock version deck without deck-building cards");
        if (version == null) return;
        IReadOnlyList<string> seedlockIds = candidates.First(entry => entry.Name == Seedlock).CardIds;
        // 打的牌从版本自己的表里挑：主牌表里有、别的术士候选（Seedlock）没有的随从，费用合计出得起。
        var played = version.Cards.Select(card => card.Id).Distinct()
            .Where(id => main.Contains(id) && !seedlockIds.Contains(id) && Cards.FromId(id).Type == CardType.MINION
                && Cards.FromId(id).Cost <= 4)
            .Take(2).ToList();
        Check(played.Count == 2, "the version has two own-list minions outside XL Seedlock to play: " + string.Join(",", played));
        if (played.Count < 2) return;
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player2HeroCard = version.Hero, Player2HeroClass = version.Hero.Class,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList(),
            Player2Deck = version.Cards.ToList() });
        game.StartGame();
        Controller me = game.Player1, them = game.Player2;
        MechanicProof.EndTurn(me);
        MechanicProof.Mana(them, 10);
        MechanicProof.SetHand(them, played.ToArray());
        foreach (string id in played) PlayAndAnswer(game, them, id);
        MechanicProof.EndTurn(them);
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        int RowOf(string archetype) => Enumerable.Range(CandidateRow(0), Observation.MaxCandidates)
            .First(row => observation.Deck[row] == Archetypes.IndexOf(archetype));
        double priorSum = candidates.Sum(entry => entry.Share);
        for (int i = 0; i < candidates.Count; i++)
        {
            Archetypes.Entry entry = candidates[i];
            int match = played.Count(id => entry.Contains(id));
            int exclude = played.Count(id => union.Contains(id)) - match;
            int unseen = entry.CardIds.Count(id => !played.Contains(id));
            int row = RowOf(entry.Name);
            Check(observation.Num1(row, 1) == match && observation.Num1(row, 2) == exclude && observation.Num1(row, 3) == unseen,
                $"{entry.Name}: match {observation.Num1(row, 1)}=={match}, exclude {observation.Num1(row, 2)}=={exclude}, unseen {observation.Num1(row, 3)}=={unseen}");
            int prior = (int)Math.Round(entry.Share / priorSum * 10000);
            if (exclude > 0)
                Check(observation.Num1(row, 4) < prior, $"{entry.Name} took an exclusion, so its posterior dropped below the prior");
            else
                Check(observation.Num1(row, 4) >= prior, $"{entry.Name} took no exclusion, so evidence did not hurt it");
        }
        int boarlock = RowOf("Boarlock"), seedlock = RowOf(Seedlock);
        Check(observation.Num1(boarlock, 2) == 0 && observation.Num1(boarlock, 2) < observation.Num1(seedlock, 2),
            "the true archetype excludes none of its own version's cards; XL Seedlock excludes them all");
        Check(observation.Num1(boarlock, 3) == main.Count - played.Count,
            "the unseen count of the main list drops by exactly the played cards");
    }

    // 换牌的时候三行候选也在：身份和占比都在，公开的数都是 0（什么都还没打过），激活计数是 0，动作张量是 0 行。
    private static void MulliganCarriesCandidates()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        // 换牌局面用不着卡牌行为，只要求牌表装得起来：Exodia Mage 的一个版本就行（带乐队/齐利亚斯也装得起来，
        // Runner.NewGame 照 DeckList.Sideboards 带上备牌）。
        DeckList mage = decks.First(deck => deck.Archetype == ExodiaMage);
        Game game = Runner.NewGame(new GameSpec(boarlock, mage, Seed: 1, FirstPlayer: 1));
        Controller me = game.Player1, them = game.Player2;
        Check(me.Choice?.ChoiceType == ChoiceType.MULLIGAN, "the first player's mulligan is pending");
        var legal = Runner.Legal(game);
        Observation observation = Observation.Build(game, me, legal);
        Check(observation.Mulligan && observation.ActionCount == 0, "the mulligan decision has an empty action tensor");
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        double priorSum = candidates.Sum(entry => entry.Share);
        for (int i = 0; i < Observation.MaxCandidates; i++)
        {
            int row = CandidateRow(i);
            if (i < candidates.Count)
                Check(observation.Kind(row) == Observation.KindCandidate && observation.Deck[row] == Archetypes.IndexOf(candidates[i].Name)
                    && observation.Num1(row, 0) == candidates[i].Share
                    && observation.Num1(row, 4) == (int)Math.Round(candidates[i].Share / priorSum * 10000)
                    && Enumerable.Range(1, 3).Concat(Enumerable.Range(5, Observation.Width - 5)).All(slot => observation.Num1(row, slot) == 0),
                    $"the mulligan's candidate row {i} carries the identity, the share and the prior-as-posterior only");
            else
                Check(observation.Deck[row] == Observation.None
                    && Enumerable.Range(0, Observation.Width).All(slot => observation.Num1(row, slot) == 0),
                    $"the mulligan's candidate row {i} is padding beyond the file's {candidates.Count}");
        }
        int activation = observation.CountStart - Observation.ActivationRows;
        Check(observation.Num1(activation, 0) == 0, "the mulligan's activation row is zero");
    }

    // 一个职业的原型多于观测的候选行数（8）：装载即报错，不截断——观测只有 8 行候选，装载闸与它同源
    // （Archetypes.MaxCandidates = Observation.MaxCandidates，原来装载闸 12 比行数宽，多出的原型会在编码时被静默截掉）；
    // 8 个正好装下。装载失败不留半张表，装过之后把真表装回来。
    private static void TheMetaRefusesMoreThanEight()
    {
        string path = Path.Combine(Path.GetTempPath(), "solostone-archetypes-overfull.json");
        File.WriteAllText(path, "{\"archetypes\":[" + string.Join(",", Enumerable.Range(1, 9).Select(i =>
            $"{{\"name\":\"Extra {i}\",\"card_class\":\"Warlock\",\"share_class\":0.1,\"card_ids\":[],\"versions\":[]}}")) + "]}");
        int before = Archetypes.Table.Count;
        try
        {
            Check(Throws(() => Archetypes.Load(path)), "loading a class with more than the eight candidate rows fails at load");
            Check(Archetypes.Table.Count == before, "a failed load leaves the previous table in place");
            File.WriteAllText(path, "{\"archetypes\":[" + string.Join(",", Enumerable.Range(1, 8).Select(i =>
                $"{{\"name\":\"Fits {i}\",\"card_class\":\"Warlock\",\"share_class\":0.1,\"card_ids\":[],\"versions\":[]}}")) + "]}");
            Check(!Throws(() => Archetypes.Load(path)), "a class with exactly eight archetypes loads");
            Check(Archetypes.Table.Count == 8, "the eight-archetype table took over");
        }
        finally { File.Delete(path); }
        Archetypes.Load(DeckList.FindFile(MetaFile));
        Check(Archetypes.Table.Count == before, "the real meta table is back in place");
    }

    // 对手时钟特征（SOLOSTONE_OPP_CLOCK，缺省关，Archetypes.TurnClock 进候选行 6–11 格）：关=观测逐位不变
    // （六格全零、旗标还原后再建一份与第一份关态逐位一致）；开=只有这六格变（逐字节差异全部落在候选行的 6–11 格，
    // 卡/第二卡/deck 字节一行不动），每行的值按目录 join 现算比对（回合三数 Clip 0–99、占比万分比、has_curve 位；
    // 目录没的原型六格全零；补空行也全零）；换牌期照常写格。对手职业选 Priest 是数据面的：meta 的 5 个牧师原型
    // 里 4 个在时钟目录、1 个（克苏恩法术OTK牧）不在——有曲线行和无曲线行在同一段候选里都练到。旗标是进程级的，
    // 走完还原，其他段照旧在关态下跑。
    private static void OppClockFeature()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = false,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.PRIEST,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList() });
        game.StartGame();
        Controller me = game.Player1, them = game.Player2;
        var legal = Runner.Legal(game);
        IReadOnlyList<Archetypes.Entry> candidates = Archetypes.ForClass(them.Hero.Card.Class);
        Check(candidates.Count == 5, "the meta file has five Priest archetypes");
        Check(candidates.Count(entry => entry.Clock.HasCurve) == 4,
            "four of them carry a clock row in the catalog (the fifth marks has_curve=0 as its no-prior state)");

        // 旗标开时的每行断言：目录里有曲线的行六格对现算的期望值（proof 自己 join 一遍，不手抄目录），
        // 目录没有的行和补空行六格全零。
        void ExpectClockRows(Observation observation, string what)
        {
            SabberStoneCore.Loader.Catalogs.TryGet("opponent-turn-clock", out var clock);
            var clockRows = clock.GetProperty("archetypes");
            for (int i = 0; i < Observation.MaxCandidates; i++)
            {
                int row = CandidateRow(i);
                if (i >= candidates.Count)
                {
                    Check(Enumerable.Range(0, Observation.Width).All(slot => observation.Num1(row, slot) == 0),
                        what + ": padding row " + i + " stays all zero");
                    continue;
                }
                string name = candidates[i].Name;
                if (!candidates[i].Clock.HasCurve)
                {
                    Check(Enumerable.Range(6, 6).All(slot => observation.Num1(row, slot) == 0),
                        $"{what}: {name} has no clock row, its six slots stay zero (has_curve=0 is the no-prior mark)");
                    continue;
                }
                var curveRow = clockRows.GetProperty(name);
                int Cell(string cell) => Math.Clamp(curveRow.GetProperty(cell).GetInt32(), 0, 99);
                int Share(string cell) => Math.Clamp((int)Math.Round(curveRow.GetProperty(cell).GetDouble() * 10000), 0, 10000);
                Check(observation.Num1(row, 11) == 1, what + ": " + name + " carries has_curve=1 in slot 11");
                Check(observation.Num1(row, 6) == Cell("p25") && observation.Num1(row, 7) == Cell("p50")
                        && observation.Num1(row, 8) == Cell("p75"),
                    $"{what}: {name}'s p25/p50/p75 ({Cell("p25")}/{Cell("p50")}/{Cell("p75")}) sit in slots 6-8");
                Check(observation.Num1(row, 9) == Share("le19_share") && observation.Num1(row, 10) == Share("ge30_share"),
                    $"{what}: {name}'s shares sit in slots 9-10 as ten-thousandths");
                Check(observation.Num1(row, 0) == candidates[i].Share && observation.Num1(row, 4) > 0,
                    what + ": the share and belief slots are untouched by the clock slots");
            }
        }

        Observation off = Observation.Build(game, me, legal);
        byte[] offBytes = off.Bytes();
        for (int i = 0; i < Observation.MaxCandidates; i++)
            Check(Enumerable.Range(6, 6).All(slot => off.Num1(CandidateRow(i), slot) == 0),
                "the flag stays off by default: candidate row " + i + " keeps its clock slots at zero");

        Archetypes.OppClock = true;
        byte[] onBytes;
        try
        {
            Observation on = Observation.Build(game, me, legal);
            onBytes = on.Bytes();
            ExpectClockRows(on, "the flag-on observation");
            int first = CandidateRow(0);
            for (int row = 0; row < off.Rows; row++)
            {
                int head = row * Observation.RowStride;
                Check(onBytes[head..(head + 12)].SequenceEqual(offBytes[head..(head + 12)]),
                    "row " + row + "'s card, second-card and deck bytes are untouched by the clock flag");
                for (int slot = 0; slot < Observation.Width; slot++)
                {
                    int at = head + 12 + slot * 2;
                    if (onBytes[at] == offBytes[at] && onBytes[at + 1] == offBytes[at + 1]) continue;
                    Check(row >= first && row < Observation.FixedRows && slot >= 6 && slot <= 11,
                        $"a differing cell sits in a candidate row's clock slots (row {row} slot {slot} differs)");
                }
            }
            Check(!onBytes.SequenceEqual(offBytes), "the flag-on observation differs from the flag-off one (the feature is present)");

            // 换牌期照常写格：那时 belief 退化为先验，曲线正是唯一可用的对手时序先验（设计第 2 节）。
            var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
            DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
            DeckList priest = decks.First(deck => deck.Archetype == "Big Questline Priest");
            Game mulligan = Runner.NewGame(new GameSpec(boarlock, priest, Seed: 1, FirstPlayer: 1));
            Check(mulligan.Player1.Choice?.ChoiceType == ChoiceType.MULLIGAN, "the mulligan is pending");
            ExpectClockRows(Observation.Build(mulligan, mulligan.Player1, Runner.Legal(mulligan)), "the mulligan's observation");
        }
        finally { Archetypes.OppClock = false; }
        Check(Observation.Build(game, me, legal).Bytes().SequenceEqual(offBytes),
            "with the flag restored the observation is byte-identical to the first flag-off build");
    }

    // 我的卡组行（种类 16，在候选行之前的那一行）：Deck 是自己的原型序号（版本牌表的多重集匹配，换牌时整副牌
    // 都看得见，恰好配上自己的那副）、num[0] 是牌数、num[1] 是单卡最多几张（1 即高地）。没登记的牌表三样都退回
    // 看得见的重建：−1、牌库加手牌的张数、最多的那一叠。
    private static void OwnDeckRowNamesMyDeck()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        DeckList mage = decks.First(deck => deck.Archetype == ExodiaMage);
        Game game = Runner.NewGame(new GameSpec(boarlock, mage, Seed: 1, FirstPlayer: 1));
        Controller me = game.Player1, them = game.Player2;
        Check(me.Choice?.ChoiceType == ChoiceType.MULLIGAN, "the mulligan is pending");
        int own = OwnDeckRow;
        Observation mine = Observation.Build(game, me, Runner.Legal(game));
        Check(mine.Kind(own) == Observation.KindOwnDeck, "the own-deck row sits between the hero rows and the candidate rows");
        Check(mine.Deck[own] == Archetypes.IndexOf("Boarlock"), "my registered list matches its own archetype through its version's multiset");
        Check(mine.Num1(own, 0) == boarlock.Cards.Count, "my deck size is the version list's own " + boarlock.Cards.Count);
        Check(mine.Num1(own, 1) == boarlock.Cards.GroupBy(card => card.Id, StringComparer.Ordinal).Max(group => group.Count()),
            "my max copies come from the version list itself");
        Check(Enumerable.Range(2, Observation.Width - 2).All(slot => mine.Num1(own, slot) == 0), "my own-deck row keeps slots 2-15 at zero");
        Observation theirs = Observation.Build(game, them, Array.Empty<PlayerTask>());
        Check(theirs.Deck[own] == Archetypes.IndexOf(ExodiaMage), "the second seat's row names its own archetype too");
        Check(theirs.Num1(own, 0) == mage.Cards.Count, "their deck size is their version's list (" + mage.Cards.Count + ")");

        Game plain = Setup(Wisp, Ogre, IceBlock);
        Observation filler = Observation.Build(plain, plain.Player1, Runner.Legal(plain));
        Check(filler.Deck[own] == Observation.None, "an unregistered list reads -1");
        Check(filler.Num1(own, 0) == 33, "the reconstruction counts the deck and the hand (SetHand put the dealt cards back: 30 Ogres + 3 dealt)");
        Check(filler.Num1(own, 1) == 30, "the max copies are the deck's 30 Boulderfist Ogres (CS2_200)");
    }

    // 卡组画像（Archetypes.Profile）：一副手搭的牌表，49 个数逐格和手算的一致（49 之后留 3 个 0）。
    // 牌表：小精灵×2（CS2_231，0 费随从）、自爆绵羊×2（GVG_076，2 费 1/2 野兽，亡语）、石拳食人魔（CS2_200，3 费随从）、
    // 作战傀儡（CS2_186，7 费随从）——全是中立白板加一张亡语野兽。
    private static void ProfileMatchesTheHandCount()
    {
        var list = new[] { Wisp, Wisp, Sheep, Sheep, Ogre, Golem };
        short[] profile = Archetypes.Profile(list);
        Check(profile.Length == Observation.ProfileLen, "the profile is ProfileLen long (49 numbers + 3 zeros)");
        var expected = new short[Observation.ProfileLen];
        expected[0] = 6;   // 牌数
        expected[1] = 2;   // 单卡最多几张（小精灵、自爆绵羊各两张）
        expected[2] = 6;   // 随从 6；法术、武器、场所、英雄牌、其他全 0
        expected[8] = 2;   // 随从费用 0–1 档：小精灵×2
        expected[9] = 2;   // 2 档：自爆绵羊×2
        expected[13] = 1;  // 6 档：石拳食人魔（CS2_200，卡表 COST 6；4/5 档全 0）
        expected[14] = 1;  // 7+ 档：作战傀儡（CS2_186，卡表 COST 7；3 档全 0，法术七档全 0）
        expected[23] = 2;  // 亡语 2（自爆绵羊）；战吼、发现、奥秘、嘲讽、圣盾、吸血、突袭、冲锋、风怒、剧毒、复生、冻结全 0
        // 自爆绵羊是双族：主族机械（CARDRACE 17）加附加族野兽（标签 2542，37.0.0.254477 的导出这么给；
        // Card.DecodeRaces 两个都认），所以野兽档和机械档各记 2。
        expected[36] = 2;  // 野兽 2（自爆绵羊的附加族）；恶魔、龙、海盗、鱼人、元素全 0
        expected[42] = 2;  // 机械 2（自爆绵羊的主族）；亡灵、纳迦、图腾、野猪人全 0
        expected[48] = 6;  // 中立 6（非中立 0）
        for (int slot = 0; slot < Observation.ProfileLen; slot++)
            Check(profile[slot] == expected[slot], $"profile slot {slot} reads {profile[slot]}, hand-counted {expected[slot]}");

        // ProfileOf 从一个真实局面现算：Setup 的局里我看得见的自己的牌 = 牌库 27 张石拳食人魔 + 手里
        // 艾尔文野猪（SW_075，1 费野兽）、自爆绵羊、残暴的恐龙统领（UNG_830，5 费随从），对方墓地还空着。
        Game game = Setup(Wisp, Ogre, IceBlock);
        short[] ofGame = Archetypes.ProfileOf(game.Player1);
        var expectedOfGame = new int[49];
        expectedOfGame[0] = 33;  // 牌数：牌库 30 张石拳食人魔（SetHand 把发到的牌放回了牌库）+ 手里 3 张
        expectedOfGame[1] = 30;  // 单卡最多几张：石拳食人魔 30 张
        expectedOfGame[2] = 33;  // 全是随从
        expectedOfGame[8] = 1;   // 0–1 档：艾尔文野猪（1 费）
        expectedOfGame[9] = 1;   // 2 档：自爆绵羊
        expectedOfGame[13] = 30; // 6 档：石拳食人魔×30（CS2_200，卡表 COST 6）
        expectedOfGame[12] = 1;  // 5 档：残暴的恐龙统领
        expectedOfGame[23] = 3;  // 亡语 3（自爆绵羊、艾尔文野猪、残暴的恐龙统领都带亡语）
        expectedOfGame[36] = 2;  // 野兽 2（艾尔文野猪，加自爆绵羊的附加族；恐龙统领无种族）
        expectedOfGame[42] = 1;  // 机械 1（自爆绵羊的主族）
        expectedOfGame[47] = 1;  // 非中立 1：残暴的恐龙统领（UNG_830 的 CLASS 是 9，术士——野猪术本来带它）
        expectedOfGame[48] = 32; // 中立 32（食人魔×30、野猪、绵羊）
        for (int slot = 0; slot < 49; slot++)
            Check(ofGame[slot] == expectedOfGame[slot], $"ProfileOf slot {slot} reads {ofGame[slot]}, hand-counted {expectedOfGame[slot]}");
        Check(ofGame.Length == Observation.ProfileLen, "ProfileOf is ProfileLen long too");
    }

    // 计数行带内容：墓地里放一张 鬼灵爬行者（FP1_002，2 费 1/2 野兽，亡语：召唤两只 1/1 的鬼灵蜘蛛），
    // 它那一行的 16 格逐格对上卡表。0 区域、1 张数照旧；2 类型、3 职业、4 费用、5 攻击、6 生命（武器是耐久）、
    // 7 关键字位（和实体行第 6 格同一套，抽成共享的 KeywordBits）、8 种族、9 传说、10 可收集、11 引擎有行为、12–15 为 0。
    private static void CountRowsCarryCardContent()
    {
        var game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1;
        game.Player1.GraveyardZone.Add((Minion)Entity.FromCard(me, Cards.FromId(Creeper)));
        Observation observation = Observation.Build(game, me, Runner.Legal(game));
        int row = Enumerable.Range(observation.CountStart, observation.Counts).First(at =>
            observation.Card[at] == CardIndex.Of(Creeper) && observation.Num1(at, 0) == Observation.ZoneMyGraveyard);
        Card card = Cards.FromId(Creeper);
        Check(observation.Num1(row, 0) == Observation.ZoneMyGraveyard && observation.Num1(row, 1) == 1, "one Haunted Creeper in my graveyard");
        Check(observation.Num1(row, 2) == (int)CardType.MINION, "slot 2 holds the card's type (MINION)");
        Check(observation.Num1(row, 3) == (int)card.Class, "slot 3 holds the card's class");
        Check(observation.Num1(row, 4) == 2, "the Haunted Creeper (FP1_002) costs 2 in slot 4");
        Check(observation.Num1(row, 5) == 1 && observation.Num1(row, 6) == 2, "slots 5/6 hold its table stats 1/2");
        Check((observation.Num1(row, 7) & 32) != 0 && (observation.Num1(row, 7) & ~32) == 0,
            "slot 7 carries exactly its Deathrattle bit (the shared KeywordBits, same source as the entity rows)");
        Check(observation.Num1(row, 8) == (int)Race.BEAST, "slot 8 holds its race (BEAST)");
        Check(observation.Num1(row, 9) == 0, "it is no legendary, slot 9 is 0");
        Check(observation.Num1(row, 10) == 1, "it is collectible, slot 10 is 1");
        Check(observation.Num1(row, 11) == (card.Implemented ? 1 : 0), "slot 11 mirrors the engine's own Implemented flag");
        // 计数行的关键字也拆两格：第 7 格低 8 位（鬼灵爬行者只有亡语 32）、第 12 格高 8 位（它没有，0）；13–15 照旧为 0。
        Check(observation.Num1(row, 12) == 0 && Enumerable.Range(13, 3).All(slot => observation.Num1(row, slot) == 0),
            "the Creeper's keyword high byte and slots 13-15 stay zero");
        // 我的牌库那一行也带内容（石拳食人魔 CS2_200：3 费 3/5，无关键字，无种族）。
        int deckRow = Enumerable.Range(observation.CountStart, observation.Counts).First(at =>
            observation.Card[at] == CardIndex.Of(Ogre) && observation.Num1(at, 0) == Observation.ZoneMyDeck);
        Check(observation.Num1(deckRow, 1) == 30 && observation.Num1(deckRow, 4) == 6
            && observation.Num1(deckRow, 5) == 6 && observation.Num1(deckRow, 6) == 7 && observation.Num1(deckRow, 7) == 0
            && observation.Num1(deckRow, 8) == 0, "the deck row of the Boulderfist Ogre (CS2_200) carries count 30, cost 6, 6/7, no keywords, no race");
    }

    // 计数上限 128：129 组不同的卡只写前 128 组，上限位置起诊断标志；它不是动作那道门（Overflow 仍只看动作截断）。
    private static void CountCapIsDiagnostic()
    {
        var game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1;
        var ids = Cards.All.Where(card => card.Collectible && card.Type == CardType.MINION)
            .Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal).Take(Observation.MaxCounts + 1).ToList();
        Check(ids.Count == Observation.MaxCounts + 1, "the card table has enough collectible minions for 129 groups");
        foreach (string id in ids) game.Player1.GraveyardZone.Add((Minion)Entity.FromCard(me, Cards.FromId(id)));
        Observation observation = Observation.Build(game, me, Array.Empty<PlayerTask>());
        Check(observation.Counts == Observation.MaxCounts, "the count block stops at 128 groups");
        Check((observation.OverflowReasons & ObservationOverflow.CountLimit) != 0, "the count cap sets its own diagnostic reason");
        Check(!observation.Overflow, "the count cap is not the action gate (Overflow stays the action truncation)");
    }

    // 动作张量：一个有 5 个合法动作的决定（打艾尔文野猪、打自爆绵羊、打残暴的恐龙统领、英雄技能、结束回合），
    // ActionCount 是 5，ActionCard/ActionCard2/ActionNum 每个动作一行 16 格，排法和旧的动作行逐格一致；
    // 状态行到计数段为止，不再有动作行。
    private static void ActionTensorMatchesTheOldRows()
    {
        var game = Setup(Wisp, Ogre, IceBlock);
        Controller me = game.Player1;
        MechanicProof.Mana(me, 10);
        var legal = Runner.Legal(game);
        // 引擎给随从的打出按站位出任务（Controller.Options：0..场上随从数每个位置一条；场上有一只羊，
        // 每张牌两条）——所以不钉总数，钉构成：三张手牌都有打出任务、技能和回合结束各一条。
        Check(legal.Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                .Select(task => task.Source.Id).Distinct().Count() == 3
            && legal.Count(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER) == 1
            && legal.Count(task => task.PlayerTaskType == PlayerTaskType.END_TURN) == 1,
            "the hand-built turn offers the three plays (once per board position each), the hero power and end turn (got "
            + legal.Count + " legal actions)");
        Observation observation = Observation.Build(game, me, legal);
        Check(observation.ActionCount == legal.Count, "the action tensor holds every legal action");
        Check(observation.ActionCard.Length == observation.ActionCount && observation.ActionCard2.Length == observation.ActionCount
            && observation.ActionNum.Length == observation.ActionCount * Observation.Width, "the tensor arrays are exactly ActionCount long");
        Check(observation.Card.Length == 25, "the state rows end after the count block: 18 fixed + 3 hand + 2 boards + 1 activation + 1 count");
        for (int i = 0; i < legal.Count; i++)
            Check(observation.ActionNum[i * Observation.Width] == (int)legal[i].PlayerTaskType + 1,
                $"action {i}'s first slot holds the task type ({legal[i].PlayerTaskType})");
        foreach (string id in new[] { Boar, Sheep, Dinomancer })
        {
            int at = legal.Select((task, index) => (task, index)).First(pair => pair.task.PlayerTaskType == PlayerTaskType.PLAY_CARD
                && pair.task.Source.Card.Id == id).index;
            Check(observation.ActionCard[at] == CardIndex.Of(id), $"the play of {id} names its card in ActionCard[{at}]");
            Check(observation.ActionNum[at * Observation.Width + 1] == 1, "its source is my hand (relation 1)");
            Check(observation.ActionNum[at * Observation.Width + 3] == Cards.FromId(id).Cost, "its cost slot holds the card's printed cost");
            Check(observation.ActionCard2[at] == Observation.None, "a plain play names no second card");
        }
        int power = Index(legal, legal.First(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER));
        Check(observation.ActionCard[power] == CardIndex.Of(me.Hero.HeroPower.Card.Id), "the hero power row names the power in the slot");
        int end = Index(legal, legal.First(task => task.PlayerTaskType == PlayerTaskType.END_TURN));
        Check(observation.ActionCard[end] == Observation.None, "end turn names no card");
        Check(observation.ActionCard2.All(card => card >= Observation.None), "second cards are all in range");
    }

    // 恩佐斯（BE_017）的激活引出一串选项：每个动作行的卡是那个技能，第二张卡是恩佐斯；选了操纵（BE_017t4）以后要目标：
    // 每行的卡是那个随从，第二张卡是引出这个选择的那张（恩佐斯或它的技能）。
    private static void ChoiceRowsNameTheOptionAndItsSource()
    {
        var game = LeagueCardsProof.NewGame(true, Nzoth);
        Controller me = game.Player1;
        Minion nzoth = LeagueCardsProof.Summon(game, Nzoth);
        LeagueCardsProof.Summon(game, Sheep);
        Observation before = Observation.Build(game, me, Runner.Legal(game));
        int body = Enumerable.Range(0, before.Rows).First(row => before.Card[row] == CardIndex.Of(Nzoth) && before.Kind(row) == Observation.KindMyMinion);
        Check(before.Num1(body, 10) == 0 && before.Num1(body, 11) == 1, "BE_017's board row shows no ability used and an activation available");
        Check(before.ActionCount > 0 && Enumerable.Range(0, before.ActionCount).Any(i => before.ActionCard[i] == CardIndex.Of(Nzoth)
                && before.ActionNum[i * Observation.Width] == (int)PlayerTaskType.ACTIVATE_OLD_GOD + 1),
            "activating BE_017 is one of the action rows before the activation");
        PlayerTask activate = MechanicProof.Find(me, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating BE_017 is accepted");
        var legal = Runner.Legal(game);
        Observation abilities = Observation.Build(game, me, legal);
        Check(abilities.ActionCount == 4 && legal.All(task => task is ChooseTask), "four abilities are offered");
        var offered = Enumerable.Range(0, abilities.ActionCount).Select(i => CardIndex.Ids[abilities.ActionCard[i]]).ToList();
        Check(offered.ToHashSet().SetEquals(new[] { "BE_017t3", "BE_017t4", "BE_017t5", "BE_017t6" }), "the action rows are the four abilities: " + string.Join(",", offered));
        Check(Enumerable.Range(0, abilities.ActionCount).All(i => abilities.ActionCard2[i] == CardIndex.Of(Nzoth)
                && abilities.ActionNum[i * Observation.Width + 1] == 2 && abilities.ActionNum[i * Observation.Width + 2] == 7),
            "each ability row names BE_017 as the card that asked");

        IPlayable mastery = MechanicProof.Answer(game, me, option => option.Card.Id == Mastery);
        Check(mastery != null, "Mastery of N'Zoth (BE_017t4) is among the abilities offered");
        var targets = Runner.Legal(game);
        Observation aimed = Observation.Build(game, me, legal: targets);
        var aimedAt = Enumerable.Range(0, aimed.ActionCount)
            .Select(i => (Card: CardIndex.Ids[aimed.ActionCard[i]], From: aimed.ActionCard2[i] < 0 ? "-" : CardIndex.Ids[aimed.ActionCard2[i]])).ToList();
        Check(aimedAt.Any(option => option.Card == Sheep), "the Explosive Sheep (GVG_076) is a target row: " + string.Join(" ", aimedAt));
        Check(aimedAt.All(option => option.From == Nzoth || option.From == Mastery), "each target row names BE_017 or its ability as the card that asked");
        Check(aimed.ActionNum[(aimed.ActionCount - 1) * Observation.Width] == (int)PlayerTaskType.CHOOSE + 1, "a target row is a CHOOSE row");
    }

    // 发现/检视的候选就是动作张量的行：Controller.Options 给每个候选造一条 ChooseTask.Pick，
    // Observation 的 ChooseTask 分支把候选卡写进 ActionCard、引出选择的那张牌写进 ActionCard2。液力压裂（WW_092）检视
    // 牌库底三张：底三张摆成 CS2_120、CS2_124、CS2_120——检视看的是具体的牌，同名的两张各占一行（负责人裁定可以重复），
    // 三行都点名 WW_092 是问的那张。
    private static void DiscoverCandidatesAreActionRows()
    {
        var game = LeagueCardsProof.NewGame(true, Fracking);
        Controller me = game.Player1;
        PutAtBottom(me, "CS2_120", "CS2_124", "CS2_120");
        MechanicProof.Mana(me, 10);
        LeagueCardsProof.Play(game, Fracking);
        Check(me.Choice != null, "Fracking's Look-at choice is pending");
        var legal = Runner.Legal(game);
        Check(legal.Count == 3 && legal.All(task => task is ChooseTask), "three candidates, one ChooseTask each");
        Observation candidates = Observation.Build(game, me, legal);
        Check(candidates.ActionCount == 3, "the action tensor carries all three candidates");
        var offered = Enumerable.Range(0, candidates.ActionCount).Select(i => CardIndex.Ids[candidates.ActionCard[i]]).ToList();
        Check(offered.Count(id => id == "CS2_120") == 2 && offered.Count(id => id == "CS2_124") == 1,
            $"the rows are the deck's actual three cards, two copies of CS2_120 are two rows: {string.Join(", ", offered)}");
        Check(Enumerable.Range(0, candidates.ActionCount).All(i => candidates.ActionCard2[i] == CardIndex.Of(Fracking)
                && candidates.ActionNum[i * Observation.Width] == (int)PlayerTaskType.CHOOSE + 1),
            "every candidate row names WW_092 as the card that asked and carries the CHOOSE type");
    }

    // 把 ids 放到牌库最底下，自下往上是 ids[0]、ids[1]……：都插在下标 0 处，所以倒着插（写法同 card-TSC_908 的场景）。
    private static void PutAtBottom(Controller player, params string[] idsBottomUp)
    {
        for (int i = idsBottomUp.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsBottomUp[i]),
                new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone, zonePos: 0);
    }

    private static void TooManyActionsAreCut()
    {
        Game game = Setup(Wisp, Ogre, IceBlock);
        var many = Enumerable.Range(0, Observation.MaxActions + 30).Select(_ => (PlayerTask)EndTurnTask.Any(game.Player1)).ToList();
        Observation observation = Observation.Build(game, game.Player1, many);
        Check(observation.Overflow && observation.ActionCount == Observation.MaxActions, "more legal actions than the cap are cut at the cap and said so");
        Check(observation.ActionCard.Length == Observation.MaxActions && observation.ActionNum.Length == Observation.MaxActions * Observation.Width,
            "the cut tensor arrays stay exactly ActionCount long");
        Check((observation.OverflowReasons & ObservationOverflow.ActionLimit) != 0, "action truncation has a specific diagnostic reason");
        Check(!Observation.Build(game, game.Player1, Runner.Legal(game)).Overflow, "an ordinary legal list is not cut");
    }

    // 真实的联赛对局：野猪术对三个别的原型，每个决定（换牌、选择、普通动作）都编一遍，选中的动作在自己的行里。
    private static (int Decisions, int Games, int Unfinished) RealGames()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile));
        DeckList boarlock = decks.First(deck => deck.Id == CommandLine.Boarlock);
        var others = new List<DeckList>();
        foreach (string part in new[] { "Warrior", "Mage", "Priest" })
        {
            DeckList deck = decks.FirstOrDefault(candidate => candidate.Id != boarlock.Id && candidate.Archetype.Contains(part, StringComparison.OrdinalIgnoreCase)
                && candidate.Cards.All(card => card.Implemented));
            if (deck != null) others.Add(deck);
        }
        Check(others.Count >= 2, "the meta file has implemented lists of other archetypes to play against");
        int decisions = 0, games = 0, unfinished = 0;
        foreach (DeckList other in others)
            for (int seed = 1; seed <= 2; seed++)
            {
                var encoding = new[] { new Encoding(new GreedyPolicy(seed * 2)), new Encoding(new GreedyPolicy(seed * 2 + 1)) };
                GameResult result;
                try { result = Runner.Play(new GameSpec(boarlock, other, seed, seed), encoding[0], encoding[1], check: true); }
                catch (Exception error) when (error is not Proof.Failure)
                {
                    Console.WriteLine($"  note: {other.Id} against the Boarlock list threw {error.GetType().Name}: {error.Message.Split('\n')[0]}");
                    continue;
                }
                decisions += encoding[0].Decisions + encoding[1].Decisions;
                games++;
                if (!result.Finished) unfinished++;
                Check(encoding[0].Violations.Count == 0 && encoding[1].Violations.Count == 0,
                    $"{other.Id} seed {seed}: every legal action in the real games names only entities the decider can see"
                    + $" ({encoding[0].Violations.Count + encoding[1].Violations.Count} violations, first: "
                    + encoding[0].Violations.Concat(encoding[1].Violations).FirstOrDefault() + ")");
            }
        return (decisions, games, unfinished);
    }

    private sealed class Encoding : IPolicy
    {
        private readonly IPolicy _inner;
        public Encoding(IPolicy inner) => _inner = inner;
        public int Decisions { get; private set; }
        /// <summary>可见性清点的违规清单（带座位和回合前缀）：对局里的断言异常会被走局循环吃成崩溃，
        /// 这里的违规收着，对局打完在 RealGames 里统一红。</summary>
        public List<string> Violations { get; } = new List<string>();
        public string Name => "encoding " + _inner.Name;

        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            Observation observation = Observation.Build(game, player, legal);
            PlayerTask task = _inner.Choose(game, player, legal);
            int index = Index(legal, task);
            Check(index >= 0, "the greedy policy names a legal action");
            Check(observation.MineProfile != null && observation.MineProfile.Length == Observation.ProfileLen,
                "every decision carries my deck list's profile");
            Check(observation.MineProfile[0] >= 0, "the profile's card count is a real number");
            if (observation.Mulligan)
                Check(observation.ActionCount == 0 && observation.Hand == Math.Min(Observation.MaxHand, legal.SelectMany(pick => ((ChooseTask)pick).Choices).Distinct().Count()),
                    "a mulligan decision has one hand row per card dealt and an empty action tensor");
            else if (!observation.Overflow)
                Check(observation.ActionNum[index * Observation.Width] == (int)task.PlayerTaskType + 1, "the chosen action has its own tensor row");
            Check(observation.Rows == Observation.FixedRows + observation.Hand + observation.Mine + observation.Theirs
                + Observation.ActivationRows + observation.Counts,
                "the state row blocks add up");
            Check(observation.Card.All(card => card >= Observation.None && card < CardIndex.Count), "every card index is in the vocabulary");
            Check(observation.ActionCard.All(card => card >= Observation.None && card < CardIndex.Count), "every action card index is in the vocabulary");
            int before = Violations.Count;
            TasksCarryOnlyVisibleEntities(game, player, legal, Violations);
            for (int at = before; at < Violations.Count; at++)
                Violations[at] = $"seat {player.PlayerId} turn {game.Turn}: {Violations[at]}";
            Decisions++;
            return task;
        }
    }
}
