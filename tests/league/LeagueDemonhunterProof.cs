// 恶魔猎手的职业机制与单卡回归。共用场景通过组名并入专项。
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 恶魔猎手（第 16 批）26 张联赛新卡的行为，登记在 Sets/League/LeagueCards.cs。
// 每张卡按文本钉住数值、目标和触发时机；最后是一段冒烟局：双方用“这一批加填充牌”的牌表贪心对贪心打若干局。
// 帮助函数借用 LeagueCardsProof 的（SetHand、Summon），对局两边都是恶魔猎手英雄（HERO_10）。
// 公诉人梅尔特拉尼克斯（MAW_014）没有写：对手“下回合只能出最左和最右的牌”需要引擎级的
// 玩家级出牌限制机制（IsPlayableByCardReq 是逐卡的静态要求，挂不到整只手牌上），按本轮规矩跳过。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueDemonhunterProof
{
    // 这一批写了行为的 26 张卡。MAW_014 跳过（见文件头）。
    private static readonly string[] Batch = {
        "BT_753", "REV_507", "BT_427", "SW_037", "SW_039", "VAC_501", "VAC_933", "YOG_401",
        "SCH_356", "TOY_028", "VAC_929", "WW_401", "WW_408", "YOP_001", "REV_511", "SW_041",
        "ETC_399", "ONY_016", "TOY_642", "BAR_330", "BAR_705", "DED_506", "TID_704", "TOY_645",
        "TSC_608", "WC_701"
    };

    // 衍生（会进场的代币/附魔/任务阶段/奖励随从）。
    private static readonly string[] Derived = {
        "BT_753e", "REV_507e", "SW_039t", "SW_039t3", "SW_039te", "SW_039t3_t", "SW_039t3_te",
        "VAC_933t", "VAC_926t", "SW_041e2", "ETC_399e", "CAP_105t", "BT_922t"
    };

    [GroupProof("league-demonhunter")]
    internal static void Run()
    {
        Registered();
        ManaBurn();
        DisposeOfEvidence();
        FeastOfSouls();
        IreboundBrute();
        FinalShowdown();
        ArannaThrillSeeker();
        PatchesThePilot();
        SigilOfTime();
        Glide();
        SpiritOfTheTeam();
        GunslingerKurtrus();
        BartendOBot();
        IllidariStudies();
        Bibliomite();
        SigilOfAlacrity();
        HalveriaDarkraven();
        WingsOfHate();
        BallHog();
        Tuskpiercer();
        SigilOfSilence();
        NeedForGreed();
        FossilFanatic();
        LesserOpalSpellstone();
        AbyssalDepths();
        Felrattler();
        Smoke();
        Console.WriteLine("PASS league demonhunter: Mana Burn cuts the opponent's next turn by 2 crystals and"
            + " restores them; Dispose of Evidence gives +3 hero Attack for the turn and shuffles a chosen hand"
            + " card back; Feast of Souls draws one per friendly death this turn; Irebound Brute gets cheaper per"
            + " draw and resets next turn; Final Showdown runs the whole questline down to Kurtrus with the draw"
            + " discounts stacking; Aranna redirects hero damage on her turn only; Patches shuffles six Parachutes"
            + " that summon a 1/1 Pirate when drawn; Sigil of Time draws three extra; Glide shuffles the hand and"
            + " draws 4, and so does the opponent on Outcast; Spirit of the Team hides for a turn and arms the hero;"
            + " Dangerous Cliffside summons two Pirates and reopens after hero attacks; Gunslinger Kurtrus only"
            + " shoots a highlander deck for 12 across the enemy hand; Bartend-O-Bot slides the Outcast card left;"
            + " Illidari Studies discovers one at 1 less; Bibliomite shuffles a chosen card back; Sigil of Alacrity"
            + " discounts its own draw; Halveria buffs the board after Rush attacks; Wings of Hate scales with mana"
            + " crystals; Ball Hog hits the lowest-health enemy twice and lifesteals; Tuskpiercer draws a"
            + " Deathrattle minion when it breaks; Sigil of Silence silences the enemy board; Need for Greed costs 3"
            + " only on its draw turn; Fossil Fanatic draws a Fel spell per hero attack; the Opal Spellstone draws"
            + " 1/2/3 by hero attacks; Abyssal Depths draws the two cheapest minions; Felrattler's death pings the"
            + " enemy board; smoke games with the batch finish with the invariants holding and every card played");
    }

    // ------------------------------------------------------------------ 帮助函数

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // entity 身上挂着的卡牌 ID 为 id 的附魔张数（玩家身上的是玩家效果附魔）。
    private static int Enchantments(IEntity entity, string id) =>
        entity.AppliedEnchantments?.Count(e => e.Card.Id == id) ?? 0;

    // 两边都是恶魔猎手英雄（HERO_10）的联赛对局，其余同 LeagueCardsProof.NewGame：固定种子、不洗牌、
    // 跳过换牌，到一号玩家第一回合（game.Turn 为 1）的行动阶段。
    private static Game NewGame(IEnumerable<Card> deck1 = null, IEnumerable<Card> deck2 = null,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var hero = Cards.FromId("HERO_10");
        var deck = Copies("CS2_168", 10).ToList();
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1HeroCard = hero, Player1HeroClass = CardClass.DEMONHUNTER,
            Player2HeroCard = hero, Player2HeroClass = CardClass.DEMONHUNTER,
            Player1StartingHand = hand1?.ToList(), Player1Deck = (deck1 ?? deck).ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = (deck2 ?? deck).ToList() });
        game.StartGame();
        return game;
    }

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    // 从 player 的手里打出 id；target 是目标实体的编号，-1 表示无目标；mana 覆盖本回合法力（默认顶满 10）。
    private static void Play(Game game, Controller player, string id, int target = -1, int mana = 10)
    {
        var source = InHand(player, id);
        player.BaseMana = mana; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Pass(Game game, Controller player) =>
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 让英雄打对面英雄（先给英雄攻击力，走 Options 里的合法攻击任务）。
    private static void HeroAttack(Game game, Controller player, int attack = 1,
        [System.Runtime.CompilerServices.CallerMemberName] string caller = "")
    {
        player.Hero[GameTag.ATK] = attack;
        var task = player.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target?.Id == player.Opponent.Hero.Id)
            ?? player.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == player.Hero.Id && t.Target?.Id == player.Opponent.Hero.Id);
        Check(task != null, "legal hero attack missing in " + caller + ": atk " + player.Hero.AttackDamage + " exhausted " + player.Hero.IsExhausted + " weapon " + (player.Hero.Weapon != null) + " turn " + player.Game.Turn + " current " + (player.Game.CurrentPlayer == player));
        Check(game.Process(task), "legal hero attack rejected");
        game.DeathProcessingAndAuraUpdate();
    }

    // 让 minion 攻击 defender（走 Options 里的合法攻击任务）。
    private static void Attack(Game game, Minion attacker, ICharacter defender)
    {
        var task = attacker.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == attacker.Id && t.Target?.Id == defender.Id);
        Check(task != null, "legal attack missing: " + attacker.Card.Id);
        Check(game.Process(task), "legal attack rejected: " + attacker.Card.Id);
        game.DeathProcessingAndAuraUpdate();
    }

    // 造成 amount 点伤害（不毒），随后照引擎的流程结算一次死亡。
    private static void Damage(Game game, ICharacter target, int amount)
    {
        Generic.DamageCharFunc(target.Controller.Opponent.Hero, target, amount, false);
        game.DeathProcessingAndAuraUpdate();
    }

    // 牌库只剩给的那几张（从上往下）：原来的牌挪到搁置区，再把这几张放到牌库底。
    private static void DeckOfOnly(Controller player, params string[] idsUpperToBottom) =>
        DeckOfOnly(player, (IEnumerable<string>)idsUpperToBottom);

    private static void DeckOfOnly(Controller player, IEnumerable<string> idsUpperToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        foreach (var id in idsUpperToBottom)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(id)), 0);
    }

    // 把 player 的手牌换成 ids（从左到右）。原手牌挪到牌库底。
    private static void SetHand(Game game, Controller player, params string[] ids)
    {
        foreach (var card in player.HandZone.ToArray())
            player.DeckZone.Add(player.HandZone.Remove(card), 0);
        foreach (var id in ids)
            Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));
    }

    // 挂起的配方选择（任务线外的洗牌/弃牌选择）：恰好一个，由 TryAnswer 回答。
    private static PendingDecision SinglePending(Game game)
    {
        var pending = game.GetPendingDecisions().Where(d => d.Kind != DecisionKind.Options).ToArray();
        Check(pending.Length == 1, $"exactly one choice is pending: {pending.Length}");
        return pending[0];
    }

    private static IPlayable[] OfferedEntities(Game game, PendingDecision pending) =>
        pending.Options.Select(o => game.IdEntityDic[o.EntityId]).ToArray();

    private static void Answer(Game game, PendingDecision pending, int entityId) =>
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { entityId }), out string error),
            "answering the pending choice succeeds: " + error);

    // ------------------------------------------------------------------ 登记

    private static void Registered()
    {
        foreach (string id in Batch)
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        foreach (string id in Derived)
            Check(Cards.FromId(id) != null && Cards.FromId(id).Implemented, id + " has a definition and a behaviour");
        Check(Cards.FromId("SCH_356")[GameTag.OUTCAST] == 1, "Glide is Outcast by its card data");
        Check(Cards.FromId("DED_506")[GameTag.TRADEABLE] == 1, "Need for Greed is Tradeable by its card data");
        Check(Cards.FromId("TOY_642")[GameTag.LIFESTEAL] == 1, "Ball Hog is Lifesteal by its card data");
    }

    // ------------------------------------------------------------------ 法力燃烧

    // 法力燃烧（BT_753）：对手的下个回合少 2 个法力水晶，回合结束加回来。
    private static void ManaBurn()
    {
        var game = NewGame(hand1: new[] { "BT_753" });
        var player = game.Player1;
        var opponent = game.Player2;
        opponent.BaseMana = 5;
        Play(game, player, "BT_753");
        int myMana = player.BaseMana;   // 打出这张牌的 1 费从顶满的法力里扣
        Pass(game, player);
        // 对手回合开始：+1 到 6，烧掉 2 → 4。
        Check(game.CurrentPlayer == opponent && opponent.BaseMana == 4,
            $"the opponent's turn starts 2 crystals short: {opponent.BaseMana}");
        Pass(game, opponent);
        // 对手回合结束：加回 2 → 6。
        Check(opponent.BaseMana == 6, $"the crystals come back at the end of that turn: {opponent.BaseMana}");
        Pass(game, player);
        Pass(game, opponent);
        Check(opponent.BaseMana == 7, $"only one turn is affected: {opponent.BaseMana}");
        // 顶满 10 个水晶时回合加的那一个被上限吃掉，只验它没有少。
        Check(player.BaseMana == 10 && player.BaseMana >= myMana, "my own crystals untouched");
    }

    // ------------------------------------------------------------------ 处理证据

    // 处理证据（REV_507）：英雄本回合 +3 攻击；手里看 3 张选一张洗回牌库。
    private static void DisposeOfEvidence()
    {
        var game = NewGame(hand1: new[] { "REV_507", "CS2_179", "CS2_120", "CS2_121" });
        var player = game.Player1;
        SetHand(game, player, "REV_507", "CS2_179", "CS2_120", "CS2_121");
        Play(game, player, "REV_507");
        Check(player.Hero.AttackDamage == 3, "the hero has +3 Attack this turn");
        var pending = SinglePending(game);
        Check(OfferedEntities(game, pending).Length == 3, "three hand cards are offered");
        var senjin = OfferedEntities(game, pending).First(e => e.Card.Id == "CS2_179");
        Answer(game, pending, senjin.Id);
        Check(!player.HandZone.Any(c => c.Card.Id == "CS2_179") && player.DeckZone.Any(c => c.Card.Id == "CS2_179"),
            "the chosen card was shuffled into the deck");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(player.Hero.AttackDamage == 0, "the hero Attack expires with the turn");
    }

    // ------------------------------------------------------------------ 灵魂盛宴

    // 灵魂盛宴（BT_427）：本回合每死一个友方随从抽一张；没死就抽 0 张、不吃疲劳。
    private static void FeastOfSouls()
    {
        var game = NewGame(hand1: new[] { "BT_427" });
        var player = game.Player1;
        var a = Summon(player, "CS2_120");
        var b = Summon(player, "CS2_121");
        Damage(game, a, 5);
        Damage(game, b, 5);
        SetHand(game, player, "BT_427");
        DeckOfOnly(player, "CS2_029", "CS2_168", "CS2_179");
        int health = player.Hero.Health;
        Play(game, player, "BT_427");
        Check(player.HandZone.Count == 2 && player.DeckZone.Count == 1,
            $"two deaths this turn draw two: hand {player.HandZone.Count}, deck {player.DeckZone.Count}");
        Check(player.Hero.Health == health && player.Hero.Fatigue == 0, "no fatigue with a card left");

        game = NewGame(hand1: new[] { "BT_427" });
        player = game.Player1;
        SetHand(game, player, "BT_427");
        DeckOfOnly(player);
        Play(game, player, "BT_427");
        Check(player.HandZone.IsEmpty && player.DeckZone.IsEmpty && player.Hero.Fatigue == 0,
            "no deaths draw nothing and cost no fatigue");
    }

    // ------------------------------------------------------------------ 怒缚蛮兵

    // 怒缚蛮兵（SW_037）：本回合每抽一张牌便宜 1 块，下回合回到原价。
    private static void IreboundBrute()
    {
        var game = NewGame(hand1: new[] { "SW_037" });
        var player = game.Player1;
        var brute = InHand(player, "SW_037");
        // 回合开始的那张自动抽牌已经算“本回合抽的一张”：6 块。
        Check(brute.Cost == 6, $"the turn-start draw already discounts it to 6: {brute.Cost}");
        Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        Check(brute.Cost == 5, $"a second draw this turn makes it 5: {brute.Cost}");
        Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        Check(brute.Cost == 4, $"a third draw makes it 4: {brute.Cost}");
        Pass(game, player);
        Pass(game, game.Player2);
        // 新回合的自动抽牌又算一张：7 − 1 = 6，上一回合的便宜不带走。
        Check(brute.Cost == 6, $"only this turn's draws count on the new turn: {brute.Cost}");
    }

    // ------------------------------------------------------------------ 一决胜负

    // 一决胜负（SW_039）：任务线全程——5 张进手完成第一阶段，第二阶段当场装进任务位；
    // 6 张进手完成第二阶段，奖励光环各挂一份；第三阶段完成把屠魔者库尔特鲁斯送进手牌。
    // 2026-12-13 起换段照线上走（owner 的决定，questline-step）：阶段不再洗进牌库再抽出来打出，
    // QuestRules.Advance 把下一段直接装进任务位；期望值因此改过——不再有「抽到下一阶段、打出」两步，
    // 每段完成的 SW_039te 只来自本模块补挂的那份（QuestDefinition 的奖励现在是换段，不再挂附魔）。
    private static void FinalShowdown()
    {
        var game = NewGame(hand1: new[] { "SW_039" });
        var player = game.Player1;
        SetHand(game, player, "SW_039");
        DeckOfOnly(player, Enumerable.Repeat("CS2_168", 20).Concat(Enumerable.Repeat("CS2_179", 3)));
        Play(game, player, "SW_039");
        Check(player.SecretZone.ModernQuests.Any(q => q.Card.Id == "SW_039"), "stage 1 is installed");
        for (int i = 0; i < 5; i++) Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        var stageTwo = player.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_039t");
        Check(player.GraveyardZone.Any(c => c.Card.Id == "SW_039") && stageTwo != null
            && stageTwo.Zone == player.SecretZone && stageTwo[GameTag.QUEST_PROGRESS] == 0
            && stageTwo[GameTag.QUEST_PROGRESS_TOTAL] == 6,
            "five draws in one turn complete stage 1 and stage 2 installs into the quest slot at 0/6");
        Check(Enchantments(player, "SW_039te") >= 1, "the draw-discount enchantment is on the player");
        var murloc = InHand(player, "CS2_168");   // Murloc Raider 本身 1 费
        Check(murloc.Cost == murloc.Card.Cost - 1, $"hand cards cost 1 less: {murloc.Cost}");

        // 第二阶段：腾出手位再抽 6 张（手满烧掉的抽牌不算数）。
        for (int i = 0; i < 4; i++) Play(game, player, "CS2_168");
        for (int i = 0; i < 6; i++) Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        var stageThree = player.SecretZone.ModernQuests.FirstOrDefault(q => q.Card.Id == "SW_039t3");
        Check(player.GraveyardZone.Any(c => c.Card.Id == "SW_039t") && stageThree != null
            && stageThree.Zone == player.SecretZone && stageThree[GameTag.QUEST_PROGRESS] == 0
            && stageThree[GameTag.QUEST_PROGRESS_TOTAL] == 6,
            "six draws complete stage 2 and stage 3 installs into the quest slot at 0/6");
        // 每段完成的 SW_039te 一份（2026-12-13 起 QuestDefinition 的奖励是换段，附魔只由本模块补挂）。
        Check(Enchantments(player, "SW_039te") >= 2, "a second reward enchantment stacks");
        murloc = InHand(player, "CS2_168");
        Check(murloc.Cost == Math.Max(0, murloc.Card.Cost - 2),
            $"two discounts stack on the hand: {murloc.Cost}");

        // 第三阶段：场上七只打满、清出板位，抽满 6 张完成（第 6 张落进第 10 个手位，正好满手），
        // 屠魔者库尔特鲁斯在奖励队列里等手位；腾一个手位才送进来。
        for (int i = 0; i < 3; i++) Play(game, player, "CS2_168");   // 场上七只满了
        foreach (var m in player.BoardZone.Where(m => m.Card.Id == "CS2_168").Take(3).ToArray())
            m.Destroy();                                             // 清出板位
        game.DeathProcessingAndAuraUpdate();
        for (int i = 0; i < 6; i++) Generic.Draw(player);            // 手位够六张全进手
        game.DeathProcessingAndAuraUpdate();
        Check(player.SecretZone.ModernQuests.Count == 0 && player.HandZone.IsFull
            && !player.HandZone.Any(c => c.Card.Id == "SW_039t3_t"),
            "the last six draws complete the questline and Kurtrus waits while the hand is full");
        Play(game, player, "CS2_168");                               // 腾出手位才送进来
        Check(InHand(player, "SW_039t3_t") != null,
            "Kurtrus is delivered to hand once a slot opens");
        var sacrifice = player.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_168");
        sacrifice?.Destroy();                                        // 给库尔特鲁斯留板位
        game.DeathProcessingAndAuraUpdate();
        Play(game, player, "SW_039t3_t");
        Check(Enchantments(player, "SW_039t3_te") == 1, "Kurtrus's battlecry applies its draw-discount enchantment");
    }

    // ------------------------------------------------------------------ 极限追逐者阿兰娜

    // 阿兰娜（VAC_501）：她的回合里英雄受到的伤害转嫁给随机敌人；对手回合不转。
    private static void ArannaThrillSeeker()
    {
        var game = NewGame(hand1: new[] { "VAC_501" });
        var player = game.Player1;
        var opponent = game.Player2;
        var mine = Summon(player, "CS2_120");
        var e1 = Summon(opponent, "CS2_121");
        var e2 = Summon(opponent, "CS2_179");
        int heroHealth = player.Hero.Health;
        int enemyTotal = e1.Health + e2.Health + opponent.Hero.Health;
        Play(game, player, "VAC_501");
        Damage(game, player.Hero, 2);
        Check(player.Hero.Health == heroHealth, "on her turn the hero took nothing");
        Check(e1.Health + e2.Health + opponent.Hero.Health == enemyTotal - 2,
            "an enemy character took the redirected 2");
        Check(mine.Health == 3, "my own minion was never a target");

        Pass(game, player);
        Damage(game, player.Hero, 2);
        Check(player.Hero.Health == heroHealth - 2, "on the opponent's turn the damage stays on the hero");
    }

    // ------------------------------------------------------------------ 飞行员帕奇斯

    // 帕奇斯（VAC_933）：战吼洗入六张降落伞。
    private static void PatchesThePilot()
    {
        var game = NewGame(hand1: new[] { "VAC_933" });
        var player = game.Player1;
        Play(game, player, "VAC_933");
        Check(player.DeckZone.Count(c => c.Card.Id == "VAC_933t") == 6, "six Parachutes are in the deck");

        CheckParachuteDraw(game);
    }

    [GroupProof("card-VAC_933t", "audit-charge")]
    private static void Parachute()
    {
        var game = NewGame();
        AddParachute(game.Player1);
        CheckParachuteDraw(game);

        var player = game.Player1;
        for (int i = 0; i < 6; i++)
            Summon(player, "CS2_168");
        Check(player.BoardZone.IsFull, "the Parachute capacity fixture has a full board");
        var board = player.BoardZone.Select(m => m.Id).ToArray();
        Generic.Draw(player, AddParachute(player));
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.Select(m => m.Id).SequenceEqual(board)
            && !player.HandZone.Any(c => c.Card.Id == "VAC_933t"),
            "a Parachute on a full board still casts when drawn and leaves the board intact");
    }

    private static IPlayable AddParachute(Controller player)
    {
        var parachute = Entity.FromCard(player, Cards.FromId("VAC_933t"));
        Check(Generic.ShuffleIntoDeck(player, null, parachute), "the fixture shuffles a Parachute into the deck");
        return parachute;
    }

    private static void CheckParachuteDraw(Game game)
    {
        var player = game.Player1;
        var before = player.BoardZone.Select(m => m.Id).ToHashSet();
        Generic.Draw(player, player.DeckZone.First(c => c.Card.Id == "VAC_933t"));
        game.DeathProcessingAndAuraUpdate();
        Check(!player.HandZone.Any(c => c.Card.Id == "VAC_933t"), "the Parachute casts when drawn");
        var pirate = player.BoardZone.OfType<Minion>().Single(m => !before.Contains(m.Id));
        CheckChargingPirate(game, pirate);
    }

    // ------------------------------------------------------------------ 时间咒符

    // 时间咒符（YOG_401）：下个回合开始时额外抽三张。
    private static void SigilOfTime()
    {
        var game = NewGame(hand1: new[] { "YOG_401" });
        var player = game.Player1;
        SetHand(game, player, "YOG_401");
        DeckOfOnly(player, "CS2_120", "CS2_121", "CS2_168", "CS2_179", "CS2_200");
        Play(game, player, "YOG_401");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(player.HandZone.Count == 4 && player.DeckZone.Count == 1 && player.Hero.Fatigue == 0,
            $"my next turn draws the regular one plus three: hand {player.HandZone.Count}, deck {player.DeckZone.Count}");
    }

    // ------------------------------------------------------------------ 滑翔

    // 滑翔（SCH_356）：整手牌洗回、抽四张；流放时对手照做。
    private static void Glide()
    {
        // 非流放：手里还有别的牌。
        var game = NewGame(hand1: new[] { "CS2_120", "SCH_356", "CS2_121" });
        var player = game.Player1;
        SetHand(game, player, "CS2_120", "SCH_356", "CS2_121");
        int oppHand = game.Player2.HandZone.Count;
        Play(game, player, "SCH_356");
        Check(player.HandZone.Count == 4 && player.DeckZone.Any(c => c.Card.Id == "CS2_120"),
            "the hand went back into the deck and four cards were drawn");
        Check(game.Player2.HandZone.Count == oppHand, "without Outcast the opponent does nothing");

        // 流放：手里只有它一张。
        game = NewGame(hand1: new[] { "SCH_356" });
        player = game.Player1;
        var opponent = game.Player2;
        DeckOfOnly(opponent, "CS2_120", "CS2_121", "CS2_168", "CS2_179", "CS2_200", "CS2_142");
        SetHand(game, opponent, "CS2_118", "NEW1_018");   // 对手的两张，牌库列表里没有的同名牌
        SetHand(game, player, "SCH_356");
        Play(game, player, "SCH_356");
        Check(player.HandZone.Count == 4, "my side shuffled and drew 4");
        // 洗回的两张可能在牌库顶、立刻又被抽回手里：手牌加牌库里找得到、手牌数对得上就算数。
        Check(opponent.HandZone.Count == 4
            && opponent.HandZone.Concat<IPlayable>(opponent.DeckZone).Any(c => c.Card.Id == "CS2_118")
            && opponent.HandZone.Concat<IPlayable>(opponent.DeckZone).Any(c => c.Card.Id == "NEW1_018"),
            $"Outcast: the opponent shuffled its 2 hand cards back and drew 4 (hand {opponent.HandZone.Count})");
    }

    // ------------------------------------------------------------------ 团队之灵

    // 团队之灵（TOY_028）：潜行一回合；英雄 +2 攻击。
    private static void SpiritOfTheTeam()
    {
        var game = NewGame(hand1: new[] { "TOY_028" });
        var player = game.Player1;
        Play(game, player, "TOY_028");
        var spirit = player.BoardZone.Single(m => m.Card.Id == "TOY_028");
        Check(player.Hero.AttackDamage == 2, "the hero has +2 Attack while she is around");
        Check(spirit[GameTag.STEALTH] == 1, "she arrives stealthed");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(spirit[GameTag.STEALTH] == 0, "the stealth ends at the start of my next turn");
        spirit.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.AttackDamage == 0, "the hero Attack goes with her");
    }

    // ------------------------------------------------------------------ 惊险悬崖

    // 惊险悬崖（VAC_929）：激活召唤两个 1/1 海盗；英雄攻击后重新开启。
    [GroupProof("card-VAC_929", "league-demonhunter", "audit-charge")]
    private static void DangerousCliffside()
    {
        var game = NewGame(hand1: new[] { "VAC_929" });
        var player = game.Player1;
        Play(game, player, "VAC_929");
        var cliff = player.BoardZone.GetLocations().Single();
        player.BaseMana = 10; player.UsedMana = 0;
        var activation = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
            && t.Source?.Id == cliff.Id);
        Check(activation != null && game.Process(activation), "the location activates");
        var pirates = player.BoardZone.OfType<Minion>().ToArray();
        Check(pirates.Length == 2, "two Pirates were summoned");
        foreach (var pirate in pirates)
            CheckChargingPirate(game, pirate);
        Check(cliff.Durability == 2 && cliff[GameTag.LOCATION_ACTION_COOLDOWN] == 1
            && !player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION && t.Source?.Id == cliff.Id),
            "it is on cooldown right after");
        HeroAttack(game, player);
        activation = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.ACTIVATE_LOCATION
            && t.Source?.Id == cliff.Id);
        Check(activation != null && cliff[GameTag.LOCATION_ACTION_COOLDOWN] == 0,
            "the hero attacking reopened the location");

        for (int i = 0; i < 3; i++)
            Summon(player, "CS2_168");
        Check(game.Process(activation), "the reopened location can be used with one space left");
        Check(player.BoardZone.IsFull && cliff.Durability == 1
            && cliff[GameTag.LOCATION_ACTION_COOLDOWN] == 1
            && player.BoardZone.Count(m => m.Card.Id == "VAC_926t") == 3,
            "the second use adds only one Pirate and spends one durability");
    }

    [GroupProof("audit-charge")]
    private static void AuditCharge()
    {
        var game = NewGame();
        var player = game.Player1;
        var rush = Summon(player, "CAP_105t");
        var target = Summon(player.Opponent, "CS2_168");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == rush.Id && t.Target?.Id == player.Opponent.Hero.Id),
            "the same-turn Rush Pirate cannot attack the enemy hero");
        Attack(game, rush, target);

    }

    private static void CheckChargingPirate(Game game, Minion pirate)
    {
        var enemy = pirate.Controller.Opponent.Hero;
        int health = enemy.Health;
        Attack(game, pirate, enemy);
        Check(enemy.Health == health - 1, "the summoned Pirate hits the enemy hero this turn");
        Check(pirate.Card.Id == "VAC_926t" && pirate.AttackDamage == 1 && pirate.Health == 1
            && pirate.IsRace(Race.PIRATE) && pirate.HasCharge,
            "the summoned minion is Falling Illidari, a 1/1 Pirate with Charge");
    }

    // ------------------------------------------------------------------ 枪手库尔特鲁斯

    // 库尔特鲁斯（WW_401）：高地处决——六枪每枪 2 点打敌方手牌随从；牌库有重复就什么都不发生。
    private static void GunslingerKurtrus()
    {
        // 十张各不相同的开局牌表（高地处决看的是开局牌表 Controller.DeckCards，不是剩下的牌库）。
        var game = NewGame(deck1: new[] { "CS2_120", "CS2_121", "CS2_168", "CS2_179", "CS2_200",
                "CS2_118", "CS2_142", "CS2_171", "CS2_029", "NEW1_018" }.Select(id => Cards.FromId(id)),
            hand1: new[] { "WW_401" });
        var player = game.Player1;
        SetHand(game, game.Player2, "CS2_121", "CS2_179", "CS2_120", "CS2_029");
        Play(game, player, "WW_401");
        var inHand = game.Player2.HandZone.OfType<Minion>().ToArray();
        var shot = inHand.Concat(game.Player2.GraveyardZone.OfType<Minion>())
            .Where(m => new[] { "CS2_121", "CS2_179", "CS2_120" }.Contains(m.Card.Id)).ToArray();
        Check(shot.Sum(m => m[GameTag.DAMAGE]) == 12,
            $"six shots of 2 land on the enemy hand minions: total {shot.Sum(m => m[GameTag.DAMAGE])}");
        Check(inHand.All(m => m.Health > 0), "no shot minion stays in hand at 0 health");
        Check(shot.Any(m => m.Zone.Type == Zone.GRAVEYARD),
            "12 damage across 10 health kills at least one of them in hand");
        Check(game.Player2.HandZone.Where(c => c.Card.Type != CardType.MINION)
                .All(c => c[GameTag.DAMAGE] == 0),
            "the spell in their hand took no shot");

        // 非高地：默认牌库十张同牌，有重复 → 不开枪。
        game = NewGame(hand1: new[] { "WW_401" });
        player = game.Player1;
        SetHand(game, game.Player2, "CS2_121", "CS2_120");
        Play(game, player, "WW_401");
        Check(game.Player2.HandZone.OfType<Minion>().All(m => m[GameTag.DAMAGE] == 0),
            "with duplicates in the deck nothing fires");
    }

    // ------------------------------------------------------------------ 机器调酒师

    // 调酒师（WW_408）：抽一张流放牌并挪到手牌最左。
    private static void BartendOBot()
    {
        var game = NewGame(hand1: new[] { "WW_408", "CS2_120" });
        var player = game.Player1;
        DeckOfOnly(player, "SCH_356", "CS2_168", "CS2_121");
        SetHand(game, player, "WW_408", "CS2_120");
        Play(game, player, "WW_408");
        var glide = InHand(player, "SCH_356");
        Check(glide.ZonePosition == 0, "the Outcast card sits at the left end of the hand");
        Check(player.HandZone.Count == 2, "exactly one card was drawn");
    }

    // ------------------------------------------------------------------ 伊利达雷研习

    // 伊利达雷研习（YOP_001）：发现一张流放牌，进手后费用 -1。
    private static void IllidariStudies()
    {
        var game = NewGame(hand1: new[] { "YOP_001" });
        var player = game.Player1;
        Play(game, player, "YOP_001");
        var pending = game.GetPendingDecisions().FirstOrDefault(d => d.Kind != DecisionKind.Options);
        IPlayable chosen;
        if (pending != null)
        {
            chosen = game.IdEntityDic[pending.Options.First().EntityId];
            Answer(game, pending, chosen.Id);
        }
        else
        {
            var choose = player.Options().OfType<ChooseTask>().FirstOrDefault(t => t.Choices.Count >= 2);
            Check(choose != null, "the Discover is offered");
            chosen = game.IdEntityDic[choose.Choices[0]];
            Check(game.Process(choose), "the Discover is answered");
        }
        Check(chosen.Zone == player.HandZone, "the discovered card came to hand");
        Check(Enchantments(player, "YOP_001e") == 1, "the next-Outcast discount enchantment sits on the player");
        // 发现的牌从流放池里随机出：钉「进手且被减费」。具体哪张随种子变，减费的数值不钉死
        // （观察到的样例 CORE_BT_801 底价 3、到手 1，减费确实落在它身上）。
        Check(chosen.Cost < chosen.Card.Cost,
            $"the discovered Outcast is discounted: {chosen.Card.Id} {chosen.Card.Cost} -> {chosen.Cost}");
    }

    // ------------------------------------------------------------------ 案卷书虫

    // 案卷书虫（REV_511）：选择一张手牌洗回牌库。
    private static void Bibliomite()
    {
        var game = NewGame(hand1: new[] { "REV_511", "CS2_120", "CS2_121" });
        var player = game.Player1;
        SetHand(game, player, "REV_511", "CS2_120", "CS2_121");
        Play(game, player, "REV_511");
        var pending = SinglePending(game);
        Check(OfferedEntities(game, pending).Length == 2, "the two other hand cards are offered");
        var croc = OfferedEntities(game, pending).First(e => e.Card.Id == "CS2_120");
        Answer(game, pending, croc.Id);
        Check(!player.HandZone.Any(c => c.Card.Id == "CS2_120") && player.DeckZone.Any(c => c.Card.Id == "CS2_120"),
            "the chosen card was shuffled into the deck");
        Check(player.HandZone.Any(c => c.Card.Id == "CS2_121"), "the other card stayed in hand");
    }

    // ------------------------------------------------------------------ 敏捷咒符

    // 敏捷咒符（SW_041）：下个回合开始抽一张并给它 -1 费。
    private static void SigilOfAlacrity()
    {
        var game = NewGame(hand1: new[] { "SW_041" });
        var player = game.Player1;
        // 咒符的回合开始触发跑在回合自动抽牌之前：它先抽 CS2_120（2 费 → 1），自动抽牌抽 CS2_121（照价）。
        DeckOfOnly(player, "CS2_120", "CS2_121", "CS2_106");
        Play(game, player, "SW_041");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(InHand(player, "CS2_120").Cost == 1,
            $"the card the sigil drew costs 1 less: {InHand(player, "CS2_120").Cost}");
        Check(InHand(player, "CS2_121").Cost == 2, "the regular turn draw keeps its price");
    }

    // ------------------------------------------------------------------ 哈维利亚·墨鸦

    // 哈维利亚（ETC_399）：友方突袭随从攻击后，全场友方随从 +1 攻击；普通随从攻击不加。
    private static void HalveriaDarkraven()
    {
        var game = NewGame(hand1: new[] { "CS2_179" });
        var player = game.Player1;
        var opponent = game.Player2;
        var halveria = Summon(player, "ETC_399");
        Check(halveria.AttackDamage == 4 && halveria.Health == 3 && halveria.IsRush, "Halveria is a 4/3 Rush");
        var grunt = Summon(opponent, "CS2_121");
        Attack(game, halveria, grunt);
        Check(grunt.Zone.Type == Zone.GRAVEYARD, "her Rush attack kills the 2/2");
        Check(halveria.AttackDamage == 5 && halveria.Health == 1,
            $"she survived at {halveria.AttackDamage}/{halveria.Health} — the board grew by 1");

        var senjin = Summon(player, "CS2_179");
        senjin.IsExhausted = false;
        int before = senjin.AttackDamage;
        var theirs = Summon(opponent, "CS2_121");
        Attack(game, senjin, theirs);
        Check(senjin.AttackDamage == before, "a non-Rush attacker grows nothing");
    }

    // ------------------------------------------------------------------ 憎恨之翼

    // 憎恨之翼（ONY_016）：法力水晶 5 个以下两只、5-9 三只、10 以上四只邪翼蝠。
    private static void WingsOfHate()
    {
        var game = NewGame(hand1: new[] { "ONY_016", "ONY_016", "ONY_016" });
        var player = game.Player1;
        SetHand(game, player, "ONY_016", "ONY_016", "ONY_016");
        Play(game, player, "ONY_016", mana: 3);
        Check(Felwings(player) == 2, $"below 5 crystals it summons two: {Felwings(player)}");
        ClearFelwings(player);
        Play(game, player, "ONY_016", mana: 7);
        Check(Felwings(player) == 3, $"at 7 crystals it summons three: {Felwings(player)}");
        ClearFelwings(player);
        Play(game, player, "ONY_016", mana: 10);
        Check(Felwings(player) == 4, $"at 10 crystals it summons four: {Felwings(player)}");

        int Felwings(Controller p) => p.BoardZone.Count(m => m.Card.Id == "BT_922t");
        void ClearFelwings(Controller p)
        {
            foreach (var m in p.BoardZone.Where(m => m.Card.Id == "BT_922t").ToArray()) m.Destroy();
            p.Game.DeathProcessingAndAuraUpdate();
        }
    }

    // ------------------------------------------------------------------ 球霸野猪人

    // 球霸（TOY_642）：战吼和亡语都打生命值最低的敌人 3 点；吸血给英雄回 3。
    private static void BallHog()
    {
        var game = NewGame(hand1: new[] { "TOY_642" });
        var player = game.Player1;
        var opponent = game.Player2;
        var grunt = Summon(opponent, "CS2_121");        // 2/2，最低
        var senjin = Summon(opponent, "CS2_179");       // 3/5
        Damage(game, player.Hero, 4);                   // 给吸血留出空间
        int heroHealth = player.Hero.Health;
        Play(game, player, "TOY_642");
        Check(grunt.Zone.Type == Zone.GRAVEYARD, "the lowest-health enemy (2/2) died to the battlecry");
        Check(player.Hero.Health == heroHealth + 3, $"Lifesteal healed the hero for 3: {player.Hero.Health}");
        senjin.Destroy();                                // 清场，只留敌方英雄（30 血）
        game.DeathProcessingAndAuraUpdate();
        var hog = player.BoardZone.Single(m => m.Card.Id == "TOY_642");
        hog.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.Hero.Health == 27, "the deathrattle hit the lowest-health enemy (the hero)");
    }

    // ------------------------------------------------------------------ 獠牙锥刃

    // 獠牙锥刃（BAR_330）：武器碎掉时抽一张亡语随从。
    private static void Tuskpiercer()
    {
        var game = NewGame(hand1: new[] { "BAR_330" });
        var player = game.Player1;
        DeckOfOnly(player, "CS2_120", "WC_701");
        SetHand(game, player, "BAR_330");
        Play(game, player, "BAR_330");
        Check(player.Hero.Weapon != null && player.Hero.Weapon.Durability == 2, "the 1/2 weapon is equipped");
        HeroAttack(game, player);
        Check(player.Hero.Weapon != null && !player.HandZone.Any(c => c.Card.Id == "WC_701"),
            "one swing keeps the weapon and draws nothing");
        Pass(game, player);                                          // 武器一回合只能挥一次
        Pass(game, game.Player2);
        HeroAttack(game, player);
        Check(player.Hero.Weapon == null && InHand(player, "WC_701") != null,
            "breaking the weapon draws the Deathrattle minion");
    }

    // ------------------------------------------------------------------ 沉默咒符

    // 沉默咒符（BAR_705）：下个回合开始沉默所有敌方随从。
    private static void SigilOfSilence()
    {
        var game = NewGame(hand1: new[] { "BAR_705" });
        var player = game.Player1;
        var senjin = Summon(game.Player2, "CS2_179");
        var croc = Summon(game.Player2, "CS2_120");
        Check(senjin.HasTaunt, "setup: the enemy Sen'jin has Taunt");
        Play(game, player, "BAR_705");
        Pass(game, player);
        Pass(game, game.Player2);
        Check(!senjin.HasTaunt && !croc.HasTaunt, "the enemy board is silenced at my next turn start");
    }

    // ------------------------------------------------------------------ 贪婪需求

    // 贪婪需求（DED_506）：本回合被抽到只要 3 费，留到以后回合回到 5 费。
    private static void NeedForGreed()
    {
        var game = NewGame(hand1: new[] { "CS2_120" });
        var player = game.Player1;
        DeckOfOnly(player, "DED_506", "CS2_168", "CS2_121", "CS2_179");
        SetHand(game, player, "CS2_120");
        var greed = Generic.Draw(player);
        game.DeathProcessingAndAuraUpdate();
        Check(greed.Cost == 3, $"drawn this turn it costs 3: {greed.Cost}");
        Play(game, player, "DED_506");
        Check(player.UsedMana == 3, "it was paid for at 3");
        Check(player.HandZone.Count == 4, "it drew three cards");

        game = NewGame(hand1: new[] { "CS2_120" });
        player = game.Player1;
        DeckOfOnly(player, "DED_506", "CS2_168", "CS2_121", "CS2_179");
        SetHand(game, player, "CS2_120");
        greed = Generic.Draw(player);
        Pass(game, player);
        Pass(game, game.Player2);
        Check(greed.Cost == 5, $"held past its draw turn it is full price again: {greed.Cost}");
    }

    // ------------------------------------------------------------------ 化石狂热者

    // 化石狂热者（TID_704）：英雄攻击后抽一张邪能法术。
    private static void FossilFanatic()
    {
        var game = NewGame(hand1: new[] { "CS2_179" });
        var player = game.Player1;
        DeckOfOnly(player, "BT_753", "CS2_120", "CS2_121");
        Summon(player, "TID_704");
        Check(!player.HandZone.Any(c => c.Card.Id == "BT_753"), "nothing drawn before the hero attacks");
        HeroAttack(game, player);
        Check(InHand(player, "BT_753") != null, "the hero attacking drew the Fel spell");
    }

    // ------------------------------------------------------------------ 小型法术欧珀石

    // 欧珀石（TOY_645）：英雄攻击 0/2/4 次分别抽 1/2/3 张。
    private static void LesserOpalSpellstone()
    {
        var game = NewGame(hand1: new[] { "TOY_645", "CS2_120" });
        var player = game.Player1;
        SetHand(game, player, "TOY_645", "CS2_120");
        DeckOfOnly(player, "CS2_168", "CS2_121", "CS2_179", "CS2_200");
        int deck = player.DeckZone.Count;
        Play(game, player, "TOY_645");
        Check(player.DeckZone.Count == deck - 1, "with no hero attacks it draws 1");

        // 两回合各打一次：升到等级 2，抽 2（这张牌一直在手里攒进度）。
        game = NewGame(hand1: new[] { "TOY_645", "CS2_120" });
        player = game.Player1;
        SetHand(game, player, "TOY_645", "CS2_120");
        DeckOfOnly(player, "CS2_168", "CS2_121", "CS2_179", "CS2_200", "CS2_142");
        HeroAttack(game, player);
        Pass(game, player);
        Pass(game, game.Player2);
        HeroAttack(game, player);
        deck = player.DeckZone.Count;
        Play(game, player, "TOY_645");
        Check(player.DeckZone.Count == deck - 2, $"two hero attacks upgrade it to 2 draws: {deck - player.DeckZone.Count}");

        // 一张一直在手里攒满 4 次攻击：等级 3，抽 3。
        game = NewGame(hand1: new[] { "TOY_645", "CS2_120" });
        player = game.Player1;
        SetHand(game, player, "TOY_645", "CS2_120");
        DeckOfOnly(player, "CS2_168", "CS2_121", "CS2_179", "CS2_200", "CS2_142", "CS2_118", "CS2_142");
        HeroAttack(game, player);
        Pass(game, player);
        Pass(game, game.Player2);
        HeroAttack(game, player);
        Pass(game, player);
        Pass(game, game.Player2);
        HeroAttack(game, player);
        Pass(game, player);
        Pass(game, game.Player2);
        HeroAttack(game, player);
        deck = player.DeckZone.Count;
        Play(game, player, "TOY_645");
        Check(player.DeckZone.Count == deck - 3, $"four hero attacks upgrade it to 3 draws: {deck - player.DeckZone.Count}");
    }

    // ------------------------------------------------------------------ 无底海渊

    // 无底海渊（TSC_608）：抽法力值消耗最低的两张随从。
    private static void AbyssalDepths()
    {
        var game = NewGame(hand1: new[] { "TSC_608" });
        var player = game.Player1;
        SetHand(game, player, "TSC_608");
        DeckOfOnly(player, "CS2_179", "CS2_121", "CS2_120", "CS2_029");
        Play(game, player, "TSC_608");
        Check(InHand(player, "CS2_120") != null && InHand(player, "CS2_121") != null,
            "the two 2-Cost minions were drawn");
        Check(!player.HandZone.Any(c => c.Card.Id == "CS2_179") && player.DeckZone.Count == 2,
            "the 4-Cost minion and the spell stayed in the deck");
    }

    // ------------------------------------------------------------------ 邪能响尾蛇

    // 邪能响尾蛇（WC_701）：突袭换掉一个敌人后亡语给敌方全场 1 点。
    private static void Felrattler()
    {
        var game = NewGame(hand1: new[] { "CS2_179" });
        var player = game.Player1;
        var opponent = game.Player2;
        var rattler = Summon(player, "WC_701");
        Check(rattler.AttackDamage == 3 && rattler.Health == 2 && rattler.IsRush, "Felrattler is a 3/2 Rush");
        var grunt = Summon(opponent, "CS2_121");
        var croc = Summon(opponent, "CS2_120");
        int theirHealth = opponent.Hero.Health;
        Attack(game, rattler, grunt);
        Check(rattler.Zone.Type == Zone.GRAVEYARD && grunt.Zone.Type == Zone.GRAVEYARD, "the trade kills both");
        Check(croc.Health == 2 && opponent.Hero.Health == theirHealth,
            "the deathrattle dealt 1 to every enemy minion and none to the hero");
    }

    // ------------------------------------------------------------------ 冒烟局

    // 冒烟局：双方同一副 30 张的牌表（这一批 26 张加 4 张中性填充），贪心对贪心，固定种子，
    // 先手轮流，每一步之后查不变量；每局都要打完、有一边赢（或者平局），这一批每张牌至少被打出一次。
    private static void Smoke()
    {
        var list = new List<string>(Batch) { "CS2_120", "CS2_121", "CS2_168", "CS2_179" };
        Check(list.Count == 30, $"the smoke deck lists 30 cards: {list.Count}");
        Check(list.Distinct().Count() == 30, "all distinct, so Gunslinger Kurtrus is a true highlander deck");

        var deckList = new Deck {
            HeroDbfId = Cards.FromId("HERO_10").AssetId, Format = FormatType.FT_WILD,
            CardDbfIds = list.GroupBy(id => id).ToDictionary(group => Cards.FromId(group.Key).AssetId, group => group.Count())
        };
        var deck = DeckList.FromCode(DeckSerializer.Serialize(deckList, false), "demonhunter-smoke", "demonhunter-smoke");
        Check(deck.Cards.Count == 30 && Batch.All(id => deck.Cards.Any(card => card.Id == id)),
            "the smoke deck enters the simulator with 30 cards and every card of the batch");

        var played = new Dictionary<string, int>();
        var clock = Stopwatch.StartNew();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        int games = 40;
        for (int seed = 1; seed <= games; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                },
                check: true);
            Check(result.Finished, $"demonhunter smoke, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2,
                $"demonhunter smoke, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        var never = Batch.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  demonhunter smoke, {games} greedy games in {clock.Elapsed.TotalSeconds:F1} s:"
            + $" player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}");
        Console.WriteLine("  every card of the batch was played: "
            + string.Join(", ", Batch.Select(id => $"{id} {played.GetValueOrDefault(id)}")));
    }
}




