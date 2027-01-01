using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 观察层无进展的停摆护栏（sim/league/GameWalk.cs 的 Signature 与 Run 里的连签守卫）。这里钉住：正常对局
// 与签名持续变化的慢局都不触发；假面狂欢者互死换皮的空转局（连发守卫与单回合动作上限都收不了的形状）
// 在 30 步内以 no-progress 收局、报文带现场；签名对实体号与槽位不敏感，但身材一变它就变。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class StallGuardProof
{
    [GroupProof("league-stall-guard")]
    internal static void Run()
    {
        NormalGameFinishesWithoutTheGuard();
        MutualDeathStandoffEndsAsNoProgress();
        SignatureIgnoresEntityIdsAndSlots();
        SlowGameWithChangingSignatureIsNotKilled();
        Console.WriteLine("PASS league stall guard: a normal league game and a slow game whose signature changes"
            + " every step finish untouched; the mutual-death standoff of same-card revelers replacing themselves"
            + " in place, whose attack keys rotate so neither the repeat guard nor the action cap can catch it"
            + " soon, ends within MaxRepeats actions as no progress with the scene of the last attack;"
            + " the signature ignores entity ids and board slots but moves on any real stat change");
    }

    // 正常对局（野猪术镜像，贪心对贪心——league-selfplay 的同款摆局）不受护栏影响：照常打完，没有停摆报文。
    private static void NormalGameFinishesWithoutTheGuard()
    {
        string meta = DeckList.FindFile("data/league/wild-meta-2026-12.json");
        var deck = DeckList.FromMetaFile(meta, CommandLine.Boarlock);
        var result = Runner.Play(new GameSpec(deck, deck, Seed: 1), new GreedyPolicy(1), new GreedyPolicy(2));
        Check(result.Finished && result.Error == null,
            $"a normal league game must not trip the no-progress guard: finished {result.Finished},"
            + $" turns {result.Turns}, actions {result.Actions}, error {result.Error ?? "none"}");
    }

    // 轮换着打每一条合法攻击：诊断报告 §二 里搜索就是在 12 个槽位对之间轮换，同一个键连发到不了三十，
    // 连发守卫收不了口。END_TURN 永远不选，这条策略眼里只有攻击。
    private sealed class AttackRotation : IPolicy
    {
        private int _pick;
        public string Name => "attack-rotation";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal)
        {
            var attacks = legal.Where(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK).ToList();
            return attacks.Count == 0
                ? legal.First(task => task.PlayerTaskType == PlayerTaskType.END_TURN)
                : attacks[_pick++ % attacks.Count];
        }
    }

    // 诊断报告 §四 的摆局：P1 三只假面狂欢者、P2 四只，全附变装压成 2/2（卡面是 4/4，实战循环的就是
    // 亡语复制出来的 2/2）、全部当回合在场（突进可打随从）；两家牌库各塞两只狂欢者加八张法术——
    // 亡语池挑的是牌库里的随从，法术垫库保证复制出来的永远是狂欢者，循环烧不完。
    private static Game RevelerStandoff()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = Cards.FromId("HERO_07"), Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = Cards.FromId("HERO_03"), Player2HeroClass = CardClass.ROGUE,
            Player1Deck = StandoffDeck(), Player2Deck = StandoffDeck() });
        game.StartGame();
        foreach (var (player, count) in new[] { (game.Player1, 3), (game.Player2, 4) })
            for (int i = 0; i < count; i++)
            {
                var reveler = LeagueCardsProof.Summon(player, "REV_015");
                Generic.AddEnchantmentBlock(game, Cards.FromId("REV_015t"), reveler, reveler);
            }
        return game;
    }

    private static System.Collections.Generic.List<Card> StandoffDeck() =>
        Enumerable.Repeat(Cards.FromId("CS2_029"), 8).Concat(Enumerable.Repeat(Cards.FromId("REV_015"), 2)).ToList();

    // 互死换皮的空转局：开局 12 条攻击候选（3×4 槽位对，诊断报告 §二 的对账）；每笔 2/2 换 2/2 都是
    // 两边各死一只、亡语在死者原槽位各再召一只同名同身材的即攻复制——签名逐位不变。护栏要在
    // Runner.MaxRepeats 步内按 no-progress 收局（不设护栏时这局烧满单回合 300 动作上限），报文带最后一次
    // 攻击的现场（双方狂欢者的身材与当时的挂起状态）。
    private static void MutualDeathStandoffEndsAsNoProgress()
    {
        var game = RevelerStandoff();
        var legal = Runner.Legal(game);
        Check(legal.Count(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK) == 12
                && legal.Any(task => task.PlayerTaskType == PlayerTaskType.END_TURN),
            $"the standoff opens with 12 attack candidates plus END_TURN: {legal.Count(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK)}"
            + $" attacks of {legal.Count} legal tasks");
        var result = Runner.Play(game, new AttackRotation(), new AttackRotation());
        Check(!result.Finished && !result.Crashed && result.Turns == 1 && result.Actions <= Runner.MaxRepeats
                && result.Error != null && result.Error.Contains("no progress") && result.Error.Contains("MINION_ATTACK")
                && result.Error.Contains("REV_015 a2 h2/2") && result.Error.Contains("suspended effect"),
            $"the mutual-death standoff must end within {Runner.MaxRepeats} actions as no progress, not at the action cap:"
            + $" {result.Actions} actions in turn {result.Turns}, finished {result.Finished}, crashed {result.Crashed}, error:\n{result.Error}");
    }

    // 签名对实体号与槽位不敏感：两只同牌不同实体的随从互换槽位（引擎的 BoardZone.Swap），签名一字不变；
    // 对照组：其中一只掉了 1 点血（真实战斗），签名必须变——护栏没有把「身材变了」也当成无进展。
    // 空转局本身（上一条）也在每步换一批新实体号，链条照样数满三十：实体号从头到尾不在签名里。
    private static void SignatureIgnoresEntityIdsAndSlots()
    {
        var game = RevelerStandoff();
        var first = game.Player1.BoardZone[0];
        var second = game.Player1.BoardZone[1];
        Check(first.Id != second.Id && first.Card.Id == second.Card.Id && first.AttackDamage == second.AttackDamage,
            $"the two P1 revelers are distinct entities of the same card: {first.Id}/{second.Id}, {first.Card.Id}, {first.AttackDamage}/{second.AttackDamage}");
        string before = GameWalk.Signature(game);
        game.Player1.BoardZone.Swap(first, second);
        Check(GameWalk.Signature(game) == before,
            $"swapping two same-card minions keeps the signature: {before} vs {GameWalk.Signature(game)}");
        first.Damage = 1;
        Check(GameWalk.Signature(game) != before,
            "a real stat change moves the signature: " + GameWalk.Signature(game));
    }

    // 签名持续变化的慢局不误杀：鱼人镜像连着出牌（手牌数、法力、棋盘每步都在变），一回合打满出牌、
    // 照常换手，小牌库打到疲劳收局，全程没有停摆报文。
    private static void SlowGameWithChangingSignatureIsNotKilled()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = Cards.FromId("HERO_07"), Player1HeroClass = CardClass.WARLOCK,
            Player2HeroCard = Cards.FromId("HERO_03"), Player2HeroClass = CardClass.ROGUE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_168"), 10).ToList(),
            Player1StartingHand = new[] { "CS2_168", "CS2_168", "CS2_168" }.ToList() });
        game.StartGame();
        var result = Runner.Play(game, new PlayThenEnd(), new PlayThenEnd());
        Check(result.Finished && result.Error == null && result.Turns > 1,
            $"a slow game whose signature changes every step finishes without the guard: turns {result.Turns},"
            + $" actions {result.Actions}, finished {result.Finished}, error {result.Error ?? "none"}");
    }

    // 能出鱼人就出鱼人，出不动就结束回合：让慢局里每一步都是真实出牌（手牌数、法力、棋盘跟着变）。
    private sealed class PlayThenEnd : IPolicy
    {
        public string Name => "play-then-end";
        public PlayerTask Choose(Game game, Controller player, IReadOnlyList<PlayerTask> legal) =>
            legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Id == "CS2_168")
            ?? legal.First(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
}
