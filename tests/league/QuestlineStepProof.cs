using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// 任务线换段（questline-step）：2026-12-13 起引擎照线上走（owner 的决定），一段完成的当场把下一段装进
// 任务位（Questline 页 lead：「Right after the player completes a condition, the Questline immediately puts
// the next step into play.」，原页 2026-12-13 读过、本句核过）。三条任务线（SW_091 恶魔之种、SW_433 寻求指引、
// SW_039 一决胜负）的前两段走 NextStepIntoPlay，末段的卡牌奖励照旧进手牌（手满等空位）。
// 场景：(a) 换段落位——任务位 0/N、旧的进坟场、手牌不加牌、不花费用；(b) 手满换段照换，末段奖励等空位；
// (c) 完成的那一事件不数进下一段（伤害记账和抽牌事件两条通道各证一遍，抽牌那条再证后到的抽牌照数）；
// (d) 一次结算里的超额不结转（11/12 吃 2 点，下一段从 0/12 起）；(e) 一条线在任务位时，同一段的复制、
// 另一条任务线、普通任务都不能再从手牌打出，反过来任务在位时任务线也不能（Questline 页 Notes 的两条）；
// (f) History 开着走一次换段，PowerHistory 成块、换段有 FULL_ENTITY/SHOW_ENTITY。
// 完成事件不数进下一段的引擎依据：GameEventBus.Dispatch 按派发前定好的订阅快照送事件，当场挂上的触发器
// 不在那张快照里；伤害记账那条通道的事实先送完、任务后跑，Advance 里装的监听赶不上同一批事实。
// 页面没有一句写明换段算不算「施放法术」；引擎的换段不产生打出/施放事件，「施放法术后」一类触发不响，
// (a) 里挂着的两个监听器（打出牌之后、施放法术之后）把这一读法钉住，再用打出一张法术做对照
// （2026-12-13 读过的 Questline、Quest 两页和 Advanced rulebook 都没写）。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class QuestlineStepProof
{
    private const string Seed = "SW_091";           // 恶魔之种，第一段
    private const string SeedStepTwo = "SW_091t";   // 建立连接，第二段
    private const string SeedStepThree = "SW_091t3";// 完成仪式，第三段
    private const string Tamsin = "SW_091t4";       // 枯萎化身塔姆辛，末段奖励
    private const string Showdown = "SW_039";       // 一决胜负，另一条任务线
    private const string ShowdownTwo = "SW_039t";   // 汲取动力，第二段
    private const string PlainQuest = "TLC_602";    // 走进失落之城，普通任务（「任务：」不是任务线）
    private const string Murloc = "CS2_168";        // Murloc Raider，1 费，抽牌源和填充
    private const string Coin = "GAME_005";         // The Coin，0 费法术，施放事件的对照

    [GroupProof("questline-step")]
    internal static void Run()
    {
        // 恶魔之种和一决胜负两家是 LeagueCards.cs 的旧式登记（不在 [LeagueCard] 的 LeagueVersions 里），
        // 这里查 Implemented；SW_433 家族的指纹核对归 card-SW_433。
        foreach (string id in new[] { Seed, SeedStepTwo, SeedStepThree, Tamsin, Showdown, ShowdownTwo })
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        NextStepIntoPlay();
        FullHand();
        CompletingDamageDoesNotCount();
        OverAchievementIsNotCarried();
        DrawPathDoesNotCountForTheNewStep();
        TheLineIsStillExclusive();
        HistoryOn();
        Console.WriteLine("PASS questline-step: a completed questline step puts the next one into the quest slot"
            + " at once (no hand, no mana, a full hand does not hold it), the completing event and over-achievement"
            + " carry nothing into the next step, the final card reward still waits for hand space, the line stays"
            + " exclusive, and the PowerHistory of an automatic step stays consistent");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    // 手写的监听器，挂在不在场上的实体上（zone 摘除的坑，写法同 AfterDiscoverProof 的 Recorder）。
    private sealed class Counter
    {
        public int Raised;
        public Trigger Arm(Controller player, TriggerType type) =>
            new Trigger(type) {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((g, c, s, t, k) => Raised++)
            }.Activate(Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp)));
    }

    // (a) 换段落位：12 点伤害完成第一段，建立连接直接进任务位 0/12，旧的进坟场，手牌不加牌、不花费用；
    // 下一段的触发器当场是活的（下一次伤害照数），第一段的即时奖励（吸血打 3）照发。
    private static void NextStepIntoPlay()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var player = game.Player1;
        var opponent = game.Player2;
        var plays = new Counter();
        var casts = new Counter();
        plays.Arm(player, TriggerType.AFTER_PLAY_CARD);
        casts.Arm(player, TriggerType.AFTER_CAST);
        MechanicProof.SetHand(player, Seed, Coin);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Seed));
        int playsAfterThePlay = plays.Raised, castsAfterThePlay = casts.Raised;
        var stage1 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == Seed);
        Check(stage1.Zone == player.SecretZone && stage1[GameTag.QUEST_PROGRESS] == 0
            && stage1[GameTag.QUEST_PROGRESS_TOTAL] == 12,
            "The Demon Seed installs into the quest slot at 0/12");
        int handAfterPlay = player.HandZone.Count;
        int manaAfterPlay = player.RemainingMana;
        int enemyBefore = opponent.Hero.Health;
        int ownBefore = player.Hero.Health;

        MechanicProof.Damage(game, player.Hero, 6);
        Check(stage1[GameTag.QUEST_PROGRESS] == 6, "six damage advances the first step to 6/12");
        MechanicProof.Damage(game, player.Hero, 6);

        Check(stage1.Zone == player.GraveyardZone && !player.SecretZone.ModernQuests.Any(q => q.Card.Id == Seed),
            "the completed step leaves the quest slot for the graveyard");
        var stage2 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == SeedStepTwo);
        Check(stage2.Zone == player.SecretZone && stage2[GameTag.QUEST_PROGRESS] == 0
            && stage2[GameTag.QUEST_PROGRESS_TOTAL] == 12,
            $"the completing damage puts Establish the Link into the quest slot at 0/12: "
            + $"{stage2[GameTag.QUEST_PROGRESS]}/{stage2[GameTag.QUEST_PROGRESS_TOTAL]}");
        Check(player.HandZone.Count == handAfterPlay, "the next step never entered the hand");
        Check(player.RemainingMana == manaAfterPlay, "the next step cost no mana");
        Check(opponent.Hero.Health == enemyBefore - 3 && player.Hero.Health == ownBefore - 12 + 3,
            "the finished step's immediate reward fired: 3 lifesteal damage to the enemy hero");
        // 完成的那一下不数进下一段；它自己的触发器当场是活的。
        Check(stage2[GameTag.QUEST_PROGRESS] == 0, "the completing damage does not count for the new step");
        MechanicProof.Damage(game, player.Hero, 3);
        Check(stage2[GameTag.QUEST_PROGRESS] == 3, "the new step's own trigger is live: 3 more damage counts");
        // 换段不产生打出/施放事件（页面没写明的一处，引擎的读法）：两个监听器在换段前后数不变；
        // 对照：打出一张法术，两个都各响一次（监听器本身是活的）。
        Check(plays.Raised == playsAfterThePlay && casts.Raised == castsAfterThePlay,
            $"putting the next step into play raises no play or cast event: plays {plays.Raised} (was {playsAfterThePlay}), casts {casts.Raised} (was {castsAfterThePlay})");
        Check(player.AppliedEnchantments == null, "the put-into-play step attached nothing to the player");
        MechanicProof.Play(player, MechanicProof.InHand(player, Coin));
        Check(plays.Raised == playsAfterThePlay + 1 && casts.Raised == castsAfterThePlay + 1,
            $"a spell played from hand raises both once: plays {plays.Raised}, casts {casts.Raised}");
    }

    // (b) 手满换段照换；末段的卡牌奖励照旧等手牌空位。
    private static void FullHand()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Seed, Murloc, Murloc, Murloc, Murloc, Murloc, Murloc, Murloc, Murloc, Murloc);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Seed));
        Generic.Draw(player);   // 手牌补满到 10 张
        Check(player.HandZone.IsFull, "the hand is full when the step completes");

        MechanicProof.Damage(game, player.Hero, 12);
        var stage2 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == SeedStepTwo);
        Check(stage2.Zone == player.SecretZone && player.HandZone.Count == 10,
            "a full hand does not hold the next step back: Establish the Link is in the quest slot");
        MechanicProof.Damage(game, player.Hero, 12);
        var stage3 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == SeedStepThree);
        Check(stage3.Zone == player.SecretZone && player.HandZone.Count == 10,
            "the third step also enters while the hand is full");

        MechanicProof.Damage(game, player.Hero, 12);
        Check(!player.SecretZone.ModernQuests.Any() && player.HandZone.Count == 10
            && !player.HandZone.Any(c => c.Card.Id == Tamsin),
            "the final reward does not enter a full hand: Blightborn Tamsin waits in the reward queue");
        // 腾一个手位，奖励照旧送进来。
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Murloc));
        Check(player.HandZone.Any(c => c.Card.Id == Tamsin),
            "Blightborn Tamsin is delivered once a hand slot opens");
    }

    // (c) 伤害记账通道：凑满的那一下（正好补满）不数进下一段——11/12 吃 1 点，下一段 0/12。
    private static void CompletingDamageDoesNotCount()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Seed);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Seed));
        var stage1 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == Seed);
        MechanicProof.Damage(game, player.Hero, 6);
        MechanicProof.Damage(game, player.Hero, 5);
        Check(stage1[GameTag.QUEST_PROGRESS] == 11, "eleven damage leaves the step at 11/12");
        MechanicProof.Damage(game, player.Hero, 1);
        var stage2 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == SeedStepTwo);
        Check(stage2[GameTag.QUEST_PROGRESS] == 0 && stage2[GameTag.QUEST_PROGRESS_TOTAL] == 12,
            $"the completing point does not count for the new step: it sits at "
            + $"{stage2[GameTag.QUEST_PROGRESS]}/{stage2[GameTag.QUEST_PROGRESS_TOTAL]}");
    }

    // (d) 超额不结转（Questline 页 Notes，恶魔之种 7/8 的例子）：11/12 吃 2 点，下一段 0/12 不是 1/12。
    private static void OverAchievementIsNotCarried()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Seed);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Seed));
        var stage1 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == Seed);
        MechanicProof.Damage(game, player.Hero, 6);
        MechanicProof.Damage(game, player.Hero, 5);
        MechanicProof.Damage(game, player.Hero, 2);
        Check(stage1[GameTag.QUEST_PROGRESS] == 12 && stage1.Zone == player.GraveyardZone,
            "the over-achieving instance completes the old step at 12/12");
        var stage2 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == SeedStepTwo);
        Check(stage2[GameTag.QUEST_PROGRESS] == 0,
            $"the over-achieved point is not carried: the new step starts at "
            + $"{stage2[GameTag.QUEST_PROGRESS]}/{stage2[GameTag.QUEST_PROGRESS_TOTAL]}");
    }

    // (c) 抽牌事件通道（一决胜负）：凑满的那张抽牌不数进下一段，后到的抽牌照数。
    private static void DrawPathDoesNotCountForTheNewStep()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var player = game.Player1;
        MechanicProof.SetHand(player, Showdown);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Showdown));
        var stage1 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == Showdown);
        for (int i = 0; i < 4; i++) Generic.Draw(player);
        Check(stage1[GameTag.QUEST_PROGRESS] == 4, "four draws advance Final Showdown to 4/5");
        Generic.Draw(player);
        var stage2 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == ShowdownTwo);
        Check(stage1.Zone == player.GraveyardZone && stage2.Zone == player.SecretZone
            && stage2[GameTag.QUEST_PROGRESS] == 0 && stage2[GameTag.QUEST_PROGRESS_TOTAL] == 6,
            $"the completing draw puts Gain Momentum into the quest slot at "
            + $"{stage2[GameTag.QUEST_PROGRESS]}/{stage2[GameTag.QUEST_PROGRESS_TOTAL]}");
        Generic.Draw(player);
        Check(stage2[GameTag.QUEST_PROGRESS] == 1, "a later draw counts for the new step");
    }

    // (e) 一条线在任务位时，同一段的复制、另一条任务线、普通任务都不能再从手牌打出；反过来普通任务在位时
    // 任务线也不能（Questline 页 Notes：「Only one Questline can be in play per hero at a time. …」「If you try
    // to use a Quest card while a Questline card is active, you will get a "You already have a quest active!" error,
    // and vice versa.」）。2026-12-13 以前只拒同一条的复制。
    private static void TheLineIsStillExclusive()
    {
        var game = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var player = game.Player1;
        Check(Cards.FromId(PlainQuest)[(GameTag)1192] == 0 && Cards.FromId(PlainQuest).IsQuest
            && Cards.FromId(Showdown)[QuestRules.QuestlineTag] != 0,
            "the two cards of the scenario are a plain quest and a questline");
        MechanicProof.SetHand(player, Seed, Seed, Showdown, PlainQuest);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, player.HandZone.First(c => c.Card.Id == Seed));
        Check(player.SecretZone.ModernQuests.Single().Card.Id == Seed, "the Demon Seed is in the quest slot");
        var second = player.HandZone.First(c => c.Card.Id == Seed);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, second) == null,
            "a second copy of the line is refused while it is in play");
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Showdown)) == null,
            "another questline is refused while a line is in play");
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, PlainQuest)) == null,
            "a quest is refused while a line is in play");
        Check(player.HandZone.Count == 3 && player.RemainingMana == 9, "none of the three could be played");

        // 反过来：普通任务在位，任务线不能打出。
        var other = MechanicProof.NewGame(MechanicProof.Deck(Murloc), MechanicProof.Deck());
        var seeker = other.Player1;
        MechanicProof.SetHand(seeker, PlainQuest, Seed);
        MechanicProof.Mana(seeker, 10);
        MechanicProof.Play(seeker, MechanicProof.InHand(seeker, PlainQuest));
        Check(seeker.SecretZone.ModernQuests.Any(q => q.Card.Id == PlainQuest), "the plain quest is in the quest slot");
        Check(MechanicProof.Find(seeker, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(seeker, Seed)) == null,
            "a questline is refused while a quest is in play");
    }

    // (f) History 开着走一次换段：块配平，换段有 FULL_ENTITY 和 SHOW_ENTITY，旧的进坟场有 ZONE 变更，
    // 进度和完成是 QuestRules 注释里那两种 TRIGGER 块（effectIndex 1 / 0，完成块带 QUESTLINE 关键字）。
    private static void HistoryOn()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, History = true,
            Player1Deck = MechanicProof.Deck(Murloc), Player2Deck = MechanicProof.Deck(Murloc),
            Player1StartingHand = new List<string> { Seed } });
        game.StartGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        var questEntity = MechanicProof.InHand(player, Seed);
        MechanicProof.Play(player, questEntity);
        var stage1 = player.SecretZone.ModernQuests.Single(q => q.Card.Id == Seed);
        MechanicProof.Damage(game, player.Hero, 12);

        var history = game.PowerHistory.Last;
        Check(game.PowerHistory.CurrentBlock == null, "no block is left open after the step completion");
        int starts = history.Count(e => e.PowerType == PowerType.BLOCK_START);
        int ends = history.Count(e => e.PowerType == PowerType.BLOCK_END);
        Check(starts == ends, $"block starts and ends pair up: {starts} starts, {ends} ends");
        var step = player.SecretZone.ModernQuests.Single(q => q.Card.Id == SeedStepTwo);
        Check(history.OfType<PowerHistoryBlockStart>().Count(b => b.BlockType == BlockType.TRIGGER
                && b.Source == stage1.Id && b.EffectIndex == 1) >= 1,
            "the step's progress was sent as the effectIndex-1 TRIGGER block");
        Check(history.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.TRIGGER
                && b.Source == stage1.Id && b.EffectIndex == 0
                && b.TriggerKeyword == (int)QuestRules.QuestlineTag),
            "the completion was sent as the effectIndex-0 TRIGGER block with the QUESTLINE keyword");
        Check(history.OfType<PowerHistoryFullEntity>().Any(e => e.Entity.Id == step.Id),
            "the next step entered the history as a FULL_ENTITY");
        Check(history.OfType<PowerHistoryShowEntity>().Any(e => e.Entity.Id == step.Id),
            "the next step was revealed with a SHOW_ENTITY");
        Check(history.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == step.Id
                && t.Tag == GameTag.QUEST_PROGRESS_TOTAL && t.Value == 12),
            "the next step's total is in the history");
        Check(history.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == stage1.Id
                && t.Tag == GameTag.ZONE && t.Value == (int)Zone.GRAVEYARD),
            "the finished step's move to the graveyard is in the history");
    }
}
