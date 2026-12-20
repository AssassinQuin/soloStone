using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 旧的多卡 proof（Priest2/Shaman、Warrior1/Warrior2、Deathknight/Hunter 三对）共用的脚手架。
// 不带 [GroupProof]，不会被 GroupProofs 当成一个 proof。
// 去重时把重复窗口归成下面四类样板（2026-12-20 读六份文件归类）：
//
// 1. 断言与区域查询：Check（转发 Proof.Check）、Copies（N 张同名牌）、HandIds、InHand、
//    CountIn（手牌/牌库计数）、Enchantments（某张附魔的层数）。
//    注：计划里预计的「卡表数值断言——费用、攻血、职业、种族、传说」在这六个旧文件里并不是共享样板：
//    每张卡的费用/血量断言各写在自己的检查里，期望值和说明都不同，没有可原样搬运的一段；能共用的只是上面的
//    读取/断言小工具（以及冒烟局开头的「每张牌有行为、牌表 30 张」检查，它随冒烟骨架留在各文件）。
//
// 2. 建局与上场面：NewGame（按英雄职业/英雄卡参数化的固定种子联赛对局）、DeckOf、SetHand（两个重载：
//    带 game 参数的是旧调用形式、game 未使用）、PutOnTop、PutAtBottom、DeckOfOnlyTopDown（牌库顶向下给牌）、
//    DeckOfOnlyBottomUp（牌库下向上给牌，两种语义不同不能混）、Summon（委托 LeagueCardsProof.Summon）、
//    Kill、Play（两个重载：只给 player 与显式给 game）、Pass/EndTurn（同一个结束回合断言）、GainArmor、Activate。
//
// 3. 场景运行（Deathknight/Hunter）：Scenario 把一段检查的异常记到各自文件的 Failures 列表，Where 取调用栈；
//    失败列表本身留在各文件（共享一个静态列表会让先后运行的 proof 互相污染）。
//
// 4. 冒烟局骨架：SmokeDeck（两个重载：英雄卡 ID 与英雄 dbfId）、GreedySmokePair（Priest2/Shaman：
//    「all」牌表打「copies」或镜像）、GreedyMirrorSmoke（Warrior1/2：同一副牌表镜像、可带 after 回调）、
//    SmokePairings（Deathknight/Hunter：两副牌表两两配对、种子 1..10）；每张牌至少打出一次与「最少的打出几次」检查
//    都在骨架里。牌表清单、开局前的 30 张/已实现/重名检查留在各文件（数据驱动，且文案不同）。
//
// 没有搬运的差异部分（不强行合并）：
// - Deathknight/Hunter 的 NewGame：一个开残骸（EnableCorpses）、一个开局后用 SetHand 落位手牌，语义不同，各留在文件里。
// - Answer/Offers/Pending：Priest2 走 controller.Choice，Shaman 走待回答决定系统并多一个 Pending；Hunter 与 Warrior 的
//   签名也不同，各留各的。
// - Shaman 的 HeroAttack 与 Hunter 的 HeroAttack 说明文案不同；Warrior1 的 GraveyardIds/MinionsInGraveyard/Sorted、
//   Warrior2 的 PlayMissing/Damage/Attack、Shaman 的 DeckTop 只在一个文件里出现。
// 检查信息保持英文（有些 Windows 终端会把中文输出显示成乱码）。
internal static class ProofScaffold
{
    // ---------------------------------------------------------------- 1. 断言与区域查询

    internal static void Check(bool value, string message) => Proof.Check(value, message);

    internal static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    internal static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    internal static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    internal static int CountIn(Controller player, string id, bool deck = false) => deck
        ? player.DeckZone.Count(c => c.Card.Id == id)
        : player.HandZone.Count(c => c.Card.Id == id);

    // entity 身上挂着的卡牌 ID 为 id 的附魔张数。身上一个附魔都没有时 AppliedEnchantments 是空的引用（null），不是空表。
    internal static int Enchantments(IEntity entity, string id) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    // ---------------------------------------------------------------- 2. 建局与上场面

    // 双方同职业的联赛对局：固定种子、不洗牌、狂野联赛、跳过换牌，开到一号玩家第一回合的行动阶段。
    // 牌表默认各是 10 张 CS2_168。heroCard 给了就同时设英雄卡（Warrior 的 HERO_01），不给就按 heroClass 取默认英雄。
    internal static Game NewGame(CardClass heroClass, string heroCard = null,
        IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var hero = heroCard == null ? null : Cards.FromId(heroCard);
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = hero, Player1HeroClass = heroClass,
            Player2HeroCard = hero, Player2HeroClass = heroClass,
            Player1StartingHand = hand1?.ToList(), Player1Deck = (deck1 ?? deck).ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    internal static IEnumerable<Card> DeckOf(params string[] idsTopDown) => idsTopDown.Select(Cards.FromId);

    // 把 player 的手牌换成 ids（从左到右）。原来手里的牌（开局发到的）挪到牌库底，牌库顶的顺序不变。
    internal static void SetHand(Controller player, params string[] ids)
    {
        foreach (var card in player.HandZone.ToArray())
            player.DeckZone.Add(player.HandZone.Remove(card), 0);
        foreach (var id in ids)
            Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));
    }

    // 旧调用形式（SetHand(game, player, …)）；game 参数不用，保留签名是为了不改调用点。
    internal static void SetHand(Game game, Controller player, params string[] ids) => SetHand(player, ids);

    // 往 player 的牌库顶上依次放 ids：先放的在下面，最后放的在最上面（下一次抽牌抽到它）。
    internal static void PutOnTop(Controller player, params string[] idsBottomUp) =>
        LeagueCardsProof.PutOnTop(player, idsBottomUp);

    // 往 player 的牌库底上依次放 ids：先给的在上面，最后给的在最底下。
    internal static void PutAtBottom(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var id in idsUpperToBottom)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)), 0);
    }

    // 牌库只剩 idsTopDown（第一张在牌库顶）：原来的牌挪到搁置区，再从下往上放进去。
    internal static void DeckOfOnlyTopDown(Controller player, params string[] idsTopDown)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        for (int i = idsTopDown.Length - 1; i >= 0; i--)
            Entity.FromCard(player, Cards.FromId(idsTopDown[i]), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 牌库只剩给的那几张（从上往下）：原来的牌挪到搁置区，再把这几张放到牌库底。
    internal static void DeckOfOnlyBottomUp(Controller player, params string[] idsUpperToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        PutAtBottom(player, idsUpperToBottom);
    }

    // 直接放进某一方玩家的战场，写法同 LeagueCardsProof.Summon（Deathknight/Hunter 原来的本地实现与它逐行相同）。
    internal static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    // 杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算（亡语、残骸、复生都照发）。
    internal static void Kill(Game game, Minion minion)
    {
        minion.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
    }

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标。法力顶满（照 LeagueCardsProof.Play）。
    internal static void Play(Controller player, string id, int target = -1) =>
        Play(player.Game, player, id, target);

    internal static void Play(Game game, Controller player, string id, int target = -1)
    {
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    internal static void Pass(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    internal static void EndTurn(Game game, Controller player) => Pass(game, player);

    // 给 player 的英雄加 amount 点护甲（ArmorTask，英雄技能“全副武装”走的同一个任务），随后照引擎的流程刷新一次光环。
    internal static void GainArmor(Game game, Controller player, int amount, bool opponent = false)
    {
        new ArmorTask(amount, opponent).Process(game, player, player.Hero, null, new TaskStack());
        game.DeathProcessingAndAuraUpdate();
    }

    // 激活一个地标，法力先顶满（激活有花费，照打出的做法）。
    internal static void Activate(Controller player, BoardObject location, IPlayable target = null)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        Check(player.Game.Process(new ActivateLocationTask(player, location, target)),
            "activating the location is accepted");
    }

    // ---------------------------------------------------------------- 3. 场景运行

    // 一段检查里有一条断言不成立，就停住这一段，记下说明到调用方自己的失败列表；其余各段照跑。
    internal static void Scenario(List<string> failures, string name, Action body)
    {
        try { body(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // 断言抛的是裸 Exception；别的异常是跑出来的，带上出事的那几帧，好找。
            bool assertion = error.GetType() == typeof(Exception);
            failures.Add(name + ": " + error.Message + (assertion ? "" : " @ " + Where(error)));
        }
    }

    private static string Where(Exception error) => string.Join(" <- ", (error.StackTrace ?? "").Split('\n')
        .Select(line => line.Trim()).Where(line => line.StartsWith("at ", StringComparison.Ordinal))
        .Select(line => line.Length > 120 ? line.Substring(0, 120) : line).Take(6));

    // ---------------------------------------------------------------- 4. 冒烟局骨架

    // 用引擎自带的 DeckSerializer 拼一副牌表字符串（和游戏里复制出来的一样），再照模拟器的入口读回 DeckList。
    internal static DeckList SmokeDeck(string heroId, string id, params (string Card, int Count)[] cards)
    {
        var deck = new Deck { HeroDbfId = Cards.FromId(heroId).AssetId, Format = FormatType.FT_WILD };
        foreach (var (card, count) in cards) deck.CardDbfIds[Cards.FromId(card).AssetId] = count;
        return DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }

    // 同一副牌表按卡牌 ID 逐个追加（同 ID 计次数）。
    internal static DeckList SmokeDeck(int heroDbfId, string id, params string[] cards)
    {
        var deck = new Deck { HeroDbfId = heroDbfId, Format = FormatType.FT_WILD };
        foreach (string cardId in cards)
            deck.CardDbfIds[Cards.FromId(cardId).AssetId] = deck.CardDbfIds.TryGetValue(Cards.FromId(cardId).AssetId, out int count) ? count + 1 : 1;
        return DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }

    // Priest2/Shaman 的冒烟局：一副牌表打另一副，种子 1..games，先手轮流，贪心对贪心，每一步之后查不变量；
    // 每局都要打完、有一边赢（或平局），batch 里每张牌至少被打出过一次。summary 是局数后面括号里的牌表说明。
    internal static void GreedySmokePair(DeckList mine, DeckList theirs, int games, string summary, string[] batch)
    {
        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        for (int seed = 1; seed <= games; seed++)
        {
            var spec = new GameSpec(mine, theirs, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) =>
                {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"greedy smoke game, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"greedy smoke game, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  {games} smoke games ({summary}) in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        var never = batch.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  every card of the batch was played; the least played one was played {batch.Min(id => played[id])} times");
    }

    // Warrior1/2 的冒烟局：同一副牌表镜像，种子 1..games，先手轮流，贪心对贪心，每一步之后查不变量；
    // 返回每张牌被打出的次数。after 在每一步之后调用。label 是检查信息和统计行开头的名字。
    internal static Dictionary<string, int> GreedyMirrorSmoke(string label, DeckList deck, int games,
        Action<Game, PlayerTask> after = null)
    {
        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        for (int seed = 1; seed <= games; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    after?.Invoke(game, task);
                },
                check: true);
            Check(result.Finished, $"{label}, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"{label}, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  {label}, {games} greedy games in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        return played;
    }

    // Deathknight/Hunter 的冒烟局：两副牌表按 (1,2)(2,1)(1,1)(2,2) 配对，各打种子 1..10；每局都要打完、有一边赢
    // （或平局），behaved 里每张牌至少被打出过一次。
    internal static void SmokePairings(DeckList deck1, DeckList deck2, string[] behaved)
    {
        var played = new Dictionary<string, int>();
        int games = 0;
        foreach (var (mine, theirs) in new[] { (deck1, deck2), (deck2, deck1), (deck1, deck1), (deck2, deck2) })
            for (int seed = 1; seed <= 10; seed++)
            {
                var spec = new GameSpec(mine, theirs, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
                var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                    (game, task, step) =>
                    {
                        if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                    },
                    check: true);
                games++;
                Check(result.Finished, $"smoke game {mine.Id} vs {theirs.Id}, seed {seed} did not finish: {result.Error}");
                Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                    $"smoke game {mine.Id} vs {theirs.Id}, seed {seed} finished without a result: {result.Error}");
            }
        var never = behaved.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  {games} smoke games, every card of the batch played; the least played one was played {behaved.Where(id => played.ContainsKey(id)).Min(id => played[id])} times");
    }
}
