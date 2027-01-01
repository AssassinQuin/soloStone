using System.Diagnostics;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 第 14 批圣骑士牌的行为（docs/WILD_LEAGUE_TRACKER.md 的 T2）。每张卡按卡面文本钉住数值、目标和触发时机，
// 最后一段是这一批牌的自对弈。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeaguePaladinProof
{
    private const int Seeds = 12;   // 冒烟局的局数：种子 1..Seeds，先手轮流

    // 这一批的 21 张牌。
    private static readonly string[] Batch =
    {
        "SCH_526", "SCH_302", "LEG_TTN_908", "WW_051", "WW_336", "TID_077", "TID_098", "TSC_079", "VAC_507", "BAR_873", "AV_343",
        "WORK_002", "VAC_916", "WW_337", "BAR_875", "DMF_236", "ETC_337", "RLK_921", "RLK_924", "TOY_882", "WW_344",
    };

    // 这一批带进场的衍生牌。
    private static readonly string[] Tokens = { "WW_051t", "VAC_916t2", "VAC_916t3", "WW_337t" };

    // 冒烟局的填充牌：便宜的中立随从。
    private static readonly string[] Filler = { "CS2_168", "CS2_168", "CS2_179", "CS2_179", "CS2_120", "CS2_120", "CS2_172", "CS2_172", "CS2_231" };

    [GroupProof("league-paladin")]
    internal static void Run()
    {
        foreach (string id in Batch.Concat(Tokens))
            Check(Cards.FromId(id).Implemented, id + " has a behaviour");
        LordBarov();
        GiftOfLuminance();
        CrusaderAura();
        Showdown();
        PrismaticBeam();
        Lightray();
        Myrmidon();
        RadarDetector();
        SunsapperLynessa();
        KnightOfAnointment();
        StonehearthVindicator();
        BusyBot();
        DivineBrew();
        SpiritOfTheBadlands();
        SwordOfTheFallen();
        OhMyYogg();
        Funkfin();
        SanguineSoldier();
        BloodMatriarchLiadrin();
        TrinketArtist();
        HiHoSilverwing();
        Smoke();
        Console.WriteLine("PASS league paladin: the 21 cards behave by their text (Lord Barov, Gift of Luminance, Crusader Aura, Showdown!,"
            + " Prismatic Beam, Lightray, Myrmidon, Radar Detector, Sunsapper Lynessa, Knight of Anointment, Stonehearth Vindicator,"
            + " Busy-Bot, Divine Brew, Spirit of the Badlands, Sword of the Fallen, Oh My Yogg!, Funkfin, Sanguine Soldier,"
            + " Blood Matriarch Liadrin, Trinket Artist, Hi Ho Silverwing); " + Seeds + " greedy mirror games finish with the"
            + " invariants holding and every card of the batch played");
    }

    // ---------- 下面是帮助函数，写法照 LeagueCardsProof ----------

    private static void Check(bool condition, string message) => Proof.Check(condition, message);

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    // 手牌里的第一张 id。
    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    private static string Stats(Minion minion) => $"{minion.AttackDamage}/{minion.Health}";

    private static Game NewGame(params string[] hand) => LeagueCardsProof.NewGame(true, hand);

    private static void SetHand(Game game, Controller player, params string[] ids) => LeagueCardsProof.SetHand(game, player, ids);

    private static Minion Summon(Game game, string id) => LeagueCardsProof.Summon(game, id);

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Play(Game game, string id, int target = -1) => LeagueCardsProof.Play(game, id, target);

    // 结束 player 的回合。
    private static void EndTurn(Controller player) => Check(player.Game.Process(EndTurnTask.Any(player)), "end turn is accepted");

    // 和 LeagueCardsProof.Play 一样，只是打出的一方可以指定（要在它自己的回合）。
    private static void PlayAs(Controller player, string id, int target = -1)
    {
        var game = player.Game;
        var source = InHand(player, id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    // 把 player 的牌库换成 idsTopToBottom（从牌库顶到牌库底），原来的牌挪到一旁。开局发到手的牌不受影响。
    private static void DeckOfOnly(Controller player, params string[] idsTopToBottom)
    {
        foreach (var card in player.DeckZone.ToArray())
            player.SetasideZone.Add(player.DeckZone.Remove(card));
        // 每次都放到下标 0（最底下），后放的把先放的往上顶：所以先放的离顶最近。
        for (int i = 0; i < idsTopToBottom.Length; i++)
            player.DeckZone.Add(Entity.FromCard(player, Cards.FromId(idsTopToBottom[i])), 0);
    }

    // 最近一张打完的 id 实际付了几费（引擎在付款时记在牌上）。
    private static int Paid(Controller player, string id) => player.GraveyardZone.Last(c => c.Card.Id == id)[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];

    // ---------- 逐卡检查 ----------

    // 巴罗夫领主（SCH_526，3/2）：战吼把其他所有随从的生命值变成 1；亡语对所有随从造成 1 点伤害。
    private static void LordBarov()
    {
        var game = NewGame("SCH_526");
        var player = game.Player1;
        var intact = Summon(game, "CS2_179");                        // CS2_179 Sen'jin Shieldmasta，3/5
        var hurt = Summon(game, "CS2_179"); hurt.Damage = 2;         // 3/5 受过 2 点伤
        var theirs = Summon(game.Player2, "CS2_168");                // CS2_168 Murloc Raider，2/1
        var theirsBig = Summon(game.Player2, "CS2_179");
        Play(game, "SCH_526");
        var barov = player.BoardZone.Single(m => m.Card.Id == "SCH_526");
        Check(barov.AttackDamage == 3 && barov.Health == 2, $"Lord Barov keeps its own stats, 3/2: {Stats(barov)}");
        Check(intact.AttackDamage == 3 && intact.Health == 1, $"another friendly minion is set to 3/1: {Stats(intact)}");
        Check(hurt.Health == 1, $"a damaged minion is set to 1 Health as well: {Stats(hurt)}");
        Check(theirs.Health == 1 && theirsBig.Health == 1, $"enemy minions are set to 1 Health: {Stats(theirs)}, {Stats(theirsBig)}");
        Check(player.Hero.Health == 30 && game.Player2.Hero.Health == 30, "heroes are not touched");

        var late = Summon(game, "CS2_179");
        Check(late.Health == 5, $"a minion that arrives after the battlecry keeps its Health: {Stats(late)}");
        barov.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(barov.Zone.Type == Zone.GRAVEYARD, "Lord Barov dies");
        Check(intact.Zone.Type == Zone.GRAVEYARD && hurt.Zone.Type == Zone.GRAVEYARD, "the deathrattle's 1 damage kills the friendly minions that were at 1 Health");
        Check(theirs.Zone.Type == Zone.GRAVEYARD && theirsBig.Zone.Type == Zone.GRAVEYARD, "and the enemy minions that were at 1 Health");
        Check(late.AttackDamage == 3 && late.Health == 4, $"a minion with more Health only loses 1: {Stats(late)}");
        Check(player.Hero.Health == 30 && game.Player2.Hero.Health == 30, "the deathrattle deals nothing to heroes");
    }

    // 流光之赐（SCH_302，3 费）：使一个随从获得圣盾，然后召唤一个它的 1/1 复制。
    private static void GiftOfLuminance()
    {
        foreach (bool enemy in new[] { false, true })
        {
            var game = NewGame("SCH_302");
            var player = game.Player1;
            var target = Summon(enemy ? game.Player2 : player, "CS2_179");
            Play(game, "SCH_302", target.Id);
            Check(target.HasDivineShield, "the target gains Divine Shield");
            var copy = player.BoardZone.Single(m => m != target);
            Check(copy.Card.Id == "CS2_179" && copy.AttackDamage == 1 && copy.Health == 1, $"a 1/1 copy of the target is summoned on my side: {Stats(copy)}");
            Check(copy.HasDivineShield, "the copy has Divine Shield, as the target does once it is copied");
            Check(game.Player2.BoardZone.Count == (enemy ? 1 : 0), "the target stays on its own side");
        }

        // 自己的战场满了：圣盾照给，复制没有位置。
        var full = NewGame("SCH_302");
        var minions = Enumerable.Range(0, 7).Select(_ => Summon(full, "CS2_168")).ToArray();
        Play(full, "SCH_302", minions[0].Id);
        Check(minions[0].HasDivineShield && full.Player1.BoardZone.Count == 7, "with a full board the target still gains Divine Shield and no copy fits");
    }

    // 十字军光环（LEG_TTN_908，4 费）：每当一个友方随从攻击时，使其获得 +2/+1。持续 3 回合。
    private static void CrusaderAura()
    {
        var game = NewGame("LEG_TTN_908");
        var player = game.Player1;
        var opponent = game.Player2;
        var first = Summon(game, "CS2_179");                         // 3/5
        var second = Summon(game, "CS2_168");                        // 2/1
        var theirs = Summon(opponent, "CS2_120");                    // 2/2
        Play(game, "LEG_TTN_908");
        Check(player.SecretZone.Count == 0 && player.SecretZone.Auras.Count == 1 && player.SecretZone.Auras[0].Card.Id == "LEG_TTN_908",
            "Crusader Aura stays in play (in the Secret zone, as an Aura) instead of going to the graveyard");
        var aura = player.SecretZone.Auras[0];
        Check(AuraSpellRules.IsActive(aura) && AuraSpellRules.Remaining(aura) == 3, "it is active and lasts 3 turns");
        Check(first.Health == 5 && second.AttackDamage == 2, "nothing changes before an attack");
        first.IsExhausted = false;                                   // Summon 召唤的随从本回合疲惫，攻击前唤醒

        Check(game.Process(MinionAttackTask.Any(player, first, opponent.Hero)), "the first minion attacks the enemy hero");
        Check(first.AttackDamage == 5 && first.Health == 6, $"the attacking minion gets +2/+1: {Stats(first)}");
        Check(second.AttackDamage == 2 && second.Health == 1, "a friendly minion that did not attack gets nothing");

        // 对手的回合：对方的随从攻击不算；我的第一个回合结束时计时走一格。
        EndTurn(player);
        Check(AuraSpellRules.Remaining(aura) == 2, "one turn has passed at the end of the turn it was played in");
        theirs.IsExhausted = false;                                  // 它是在我的回合被召唤的，这里唤醒它
        // 我方场上站着嘲讽（森金），它只能打随从；打上来 2 点伤害，正好证明它攻击时没有被光环 +2。
        Check(game.Process(MinionAttackTask.Any(opponent, theirs, first)), "an enemy minion attacks on the opponent's turn");
        Check(theirs.Zone.Type == Zone.GRAVEYARD && first.Health == 4,
            $"an enemy minion attacking is not buffed: it died on the taunt and dealt its own 2 Attack ({Stats(first)})");
        EndTurn(opponent);

        Check(game.Process(MinionAttackTask.Any(player, second, opponent.Hero)), "the second minion attacks");
        Check(second.AttackDamage == 4 && second.Health == 2, $"each friendly minion gets +2/+1 when it attacks: {Stats(second)}");
        Check(game.Process(MinionAttackTask.Any(player, first, opponent.Hero)), "the first minion attacks again");
        Check(first.AttackDamage == 7 && first.Health == 5, $"the buff is given again on a later attack (it still carries the 2 damage it took from the enemy's attack): {Stats(first)}");
        EndTurn(player);
        Check(AuraSpellRules.Remaining(aura) == 1, "two of my turns have passed");
        EndTurn(opponent);

        Check(game.Process(MinionAttackTask.Any(player, first, opponent.Hero)), "the first minion attacks on my third turn");
        Check(first.AttackDamage == 9 && first.Health == 6, $"the Aura still works on my third turn: {Stats(first)}");
        EndTurn(player);
        Check(player.SecretZone.Auras.Count == 0 && player.GraveyardZone.Any(c => c.Card.Id == "LEG_TTN_908"),
            "at the end of my third turn the Aura expires and goes to the graveyard");
        EndTurn(opponent);

        Check(game.Process(MinionAttackTask.Any(player, first, opponent.Hero)), "the first minion attacks on my fourth turn");
        Check(first.AttackDamage == 9 && first.Health == 6, $"no buff after the Aura expired; the buffs given before stay: {Stats(first)}");
    }

    // 决战！（WW_051，2 费）：双方各召唤三个 3/3 的歹徒。使你的歹徒获得突袭。
    private static void Showdown()
    {
        var game = NewGame("WW_051");
        var player = game.Player1;
        var opponent = game.Player2;
        Play(game, "WW_051");
        var mine = player.BoardZone.ToArray();
        var theirs = opponent.BoardZone.ToArray();
        Check(mine.Length == 3 && theirs.Length == 3, $"both players summon three Outlaws: {mine.Length} and {theirs.Length}");
        Check(mine.Concat(theirs).All(m => m.Card.Id == "WW_051t" && m.AttackDamage == 3 && m.Health == 3), "every Outlaw is a 3/3 (WW_051t)");
        Check(mine.All(m => m.IsRush && !m.IsExhausted), "my Outlaws have Rush and are ready to attack");
        // 这个引擎的入场疲惫标记只加给当前玩家召唤的随从（BoardZone.Add 只对 CurrentPlayer 一侧做 entry setters），
        // 轮不到对面的随从行动时它没有合法攻击，行为上和召唤失调等价；这里钉住有规则意义的部分。
        Check(theirs.All(m => !m.IsRush)
            && !player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && theirs.Contains(t.Source)),
            "the opponent's Outlaws have no Rush and no legal attack while it is my turn");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source == mine[0] && t.Target == opponent.Hero),
            "on the turn they arrive, Rush Outlaws have no attack on the enemy hero");
        Check(player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source == mine[0] && t.Target == theirs[0]),
            "but an Outlaw can attack an enemy minion right away");
        Check(game.Process(MinionAttackTask.Any(player, mine[0], theirs[0])), "an Outlaw attacks an enemy Outlaw");
        Check(mine[0].Zone.Type == Zone.GRAVEYARD && theirs[0].Zone.Type == Zone.GRAVEYARD, "3/3 into 3/3: both die");
        Check(opponent.Hero.Health == 30, "the enemy hero took nothing");

        // 自己的战场只剩两个空位：自己只召唤两个，对方照常三个。
        game = NewGame("WW_051");
        player = game.Player1;
        for (int i = 0; i < 5; i++) Summon(game, "CS2_168");
        Play(game, "WW_051");
        Check(player.BoardZone.Count(m => m.Card.Id == "WW_051t") == 2 && game.Player2.BoardZone.Count == 3,
            $"with two free slots I get two Outlaws and the opponent still three: {player.BoardZone.Count(m => m.Card.Id == "WW_051t")}, {game.Player2.BoardZone.Count}");
    }

    // 棱彩光束（WW_336，7 费）：对所有敌人造成 3 点伤害。每有一个敌方随从，费用便减少 (1)。
    private static void PrismaticBeam()
    {
        var game = NewGame("WW_336");
        var player = game.Player1;
        var opponent = game.Player2;
        int Cost() => InHand(player, "WW_336").Cost;
        Check(Cost() == 7, "Prismatic Beam costs 7 with no enemy minion");
        var raider = Summon(opponent, "CS2_168");
        Check(Cost() == 6, "one enemy minion: 6");
        Summon(opponent, "CS2_120");
        Summon(game, "CS2_179");
        Check(Cost() == 5, "two enemy minions: 5, a friendly minion does not count");
        raider.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(Cost() == 6, "an enemy minion dying puts the cost back up");

        var senjin = Summon(opponent, "CS2_179");                    // 3/5
        var croco = opponent.BoardZone.Single(m => m.Card.Id == "CS2_120");   // 2/2
        var mine = player.BoardZone.Single();
        Check(Cost() == 5, "two enemy minions again: 5");
        Play(game, "WW_336");
        Check(Paid(player, "WW_336") == 5, $"5 mana was paid for it: {Paid(player, "WW_336")}");
        Check(opponent.Hero.Health == 27, $"3 damage to the enemy hero: {opponent.Hero.Health} health left");
        Check(senjin.Health == 2 && croco.Zone.Type == Zone.GRAVEYARD, $"3 damage to every enemy minion: {Stats(senjin)} left, the 2/2 is dead");
        Check(mine.AttackDamage == 3 && mine.Health == 5 && player.Hero.Health == 30, "my own characters take nothing");

        // 法术伤害 +1：4 点。
        game = NewGame("WW_336");
        player = game.Player1;
        opponent = game.Player2;
        Summon(game, "CS2_142");                                     // 狗头人地卜师：法术伤害 +1
        senjin = Summon(opponent, "CS2_179");
        Play(game, "WW_336");
        Check(opponent.Hero.Health == 26 && senjin.Health == 1, $"with Spell Damage +1 it deals 4: hero {opponent.Hero.Health}, minion {Stats(senjin)}");

        // 敌方随从多于 7 个：费用最低到 0。
        game = NewGame("WW_336");
        player = game.Player1;
        opponent = game.Player2;
        for (int i = 0; i < 7; i++) Summon(opponent, "CS2_168");
        Check(Cost() == 0, "seven enemy minions: the cost stops at 0");
        Play(game, "WW_336");
        Check(Paid(player, "WW_336") == 0 && opponent.BoardZone.IsEmpty && opponent.Hero.Health == 27, "cast for 0: the seven 2/1s die, the hero takes 3");
    }

    // 光鳐（TID_077，9 费 5/5 嘲讽）：你每打出过一张圣骑士牌，费用便减少 (1)。
    // 数值按 facts/league/wild.json（引擎加载的卡表），下面几处同。
    private static void Lightray()
    {
        var game = NewGame("TID_077");
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, player, "TID_077", "CS2_087", "CS2_168", "CS2_029", "SCH_302", "CS1_130");
        int Cost() => InHand(player, "TID_077").Cost;
        var senjin = Summon(game, "CS2_179");
        Check(Cost() == 9, "Lightray costs 9 before any Paladin card was played");
        Play(game, "CS2_087", senjin.Id);                            // 力量祝福：圣骑士
        Check(Cost() == 8, "a Paladin card played: 8");
        Play(game, "CS2_168");                                       // 鱼人袭击者：中立
        Check(Cost() == 8, "a neutral card does not count");
        Play(game, "CS2_029", opponent.Hero.Id);                     // 火球术：法师
        Check(Cost() == 8, "a Mage card does not count");
        Play(game, "SCH_302", senjin.Id);                            // 流光之赐：圣骑士、牧师双职业
        Check(Cost() == 7, "a multi-class Paladin card counts");
        Play(game, "CS1_130", opponent.Hero.Id);                     // 神圣惩戒：牧师
        Check(Cost() == 7, "a Priest card does not count");
        var lightray = Cards.FromId("TID_077");
        Check(lightray.ATK == 5 && lightray[GameTag.HEALTH] == 5 && lightray[GameTag.TAUNT] == 1, "Lightray itself is a 5/5 with Taunt");

        // 打过的圣骑士牌多于费用：最低到 0。
        game = NewGame("TID_077");
        player = game.Player1;
        SetHand(game, player, "TID_077", "CS2_087", "CS2_087", "CS2_087", "CS2_087", "CS2_087", "CS2_087", "CS2_087", "CS2_087", "CS2_087");
        senjin = Summon(game, "CS2_179");
        for (int i = 0; i < 9; i++) Play(game, "CS2_087", senjin.Id);
        Check(Cost() == 0, "nine Paladin cards played: the cost stops at 0");
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId("CS2_087")));
        Play(game, "CS2_087", senjin.Id);
        Check(Cost() == 0, "a tenth Paladin card does not take it below 0");
        Play(game, "TID_077");
        Check(player.UsedMana == 0 && player.BoardZone.Any(m => m.Card.Id == "TID_077"), "Lightray is then played for 0 (no mana was spent)");
    }

    // 纳迦侍从（TID_098，3/4）：在你对这个随从施放法术后，抽一张牌。
    private static void Myrmidon()
    {
        var game = LeagueCardsProof.NewGame(true, Copies("CS2_231", 10), Copies("CS2_231", 10), hand2: new[] { "CS2_087" });
        var player = game.Player1;
        var opponent = game.Player2;
        SetHand(game, player, "TID_098");
        Play(game, "TID_098");
        var myrmidon = player.BoardZone.Single();
        Check(Stats(myrmidon) == "3/4", $"Myrmidon is a 3/4: {Stats(myrmidon)}");

        SetHand(game, player, "CS2_087");                            // 力量祝福，带目标
        int deck = player.DeckZone.Count;
        Play(game, "CS2_087", myrmidon.Id);
        Check(HandIds(player).SequenceEqual(new[] { "CS2_231" }) && player.DeckZone.Count == deck - 1,
            $"a spell cast on it draws a card: hand [{string.Join(',', HandIds(player))}]");

        // 手牌 10 张时对它施法：法术先离手，抽到的牌不烧。
        SetHand(game, player, new[] { "CS2_087" }.Concat(Enumerable.Repeat("CS2_231", 9)).ToArray());
        deck = player.DeckZone.Count;
        int graveyard = player.GraveyardZone.Count;
        Play(game, "CS2_087", myrmidon.Id);
        Check(player.HandZone.Count == 10 && player.DeckZone.Count == deck - 1 && player.GraveyardZone.Count == graveyard + 1
            && !player.GraveyardZone.Any(c => c.Card.Id == "CS2_231"),
            $"from a full hand the drawn card is not burnt: hand {player.HandZone.Count}, deck {player.DeckZone.Count} was {deck}");

        // 对别的友方随从施法、不选目标的法术：都不抽。
        var other = Summon(game, "CS2_179");
        SetHand(game, player, "CS2_087", "CS2_093");
        deck = player.DeckZone.Count;
        Play(game, "CS2_087", other.Id);
        Play(game, "CS2_093");                                       // 神圣奉献：没有目标，对所有敌人造成 2 点伤害
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == deck, "a spell on another friendly minion and a spell with no target draw nothing");
        Check(myrmidon.Health == 4, "Myrmidon is unharmed by my own Consecration");

        // 对手的法术打到它身上：也不抽。
        int attack = myrmidon.AttackDamage;
        EndTurn(player);
        deck = player.DeckZone.Count;
        PlayAs(opponent, "CS2_087", myrmidon.Id);
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == deck && myrmidon.AttackDamage == attack + 3,
            "the opponent's spell cast on it gives the Attack but draws nothing");
    }

    // 雷达探测（TSC_079，2 费）：检视你牌库底的 5 张牌。抽取在此发现的机械牌，然后洗牌你的牌库。
    private static void RadarDetector()
    {
        var game = NewGame("TSC_079");
        var player = game.Player1;
        SetHand(game, player, "TSC_079");
        // 牌库顶 → 底：上面 8 张都不是机械，最底下 5 张（下标 0 到 4）里 3 张机械。
        string[] above = { "CS2_168", "CS2_172", "CS2_121", "CS2_120", "CS2_231", "CS2_029", "CS2_024", "CS2_089" };
        string[] bottom = { "BOT_020", "CS2_179", "GVG_058", "CS2_142", "BGS_027" };
        DeckOfOnly(player, above.Concat(bottom).ToArray());
        var bottomEntity = player.DeckZone[0];                       // BGS_027 微型机器，机械
        var before = player.DeckZone.Select(c => c.Card.Id).ToArray();
        Play(game, "TSC_079");
        Check(HandIds(player).SequenceEqual(new[] { "BGS_027", "GVG_058", "BOT_020" }),
            $"the Mechs among the bottom five cards are drawn: hand [{string.Join(',', HandIds(player))}]");
        Check(player.HandZone[0] == bottomEntity, "they are drawn as the cards themselves, not copies");
        Check(player.DeckZone.Count == 10 && !player.DeckZone.Any(c => c.Card.Id == "BOT_020" || c.Card.Id == "GVG_058" || c.Card.Id == "BGS_027"),
            "the three Mechs left the deck; the deck keeps its other ten cards (eight above the scan plus the two scanned non-Mechs)");
        Check(player.DeckZone.Count(c => c.Card.Id == "CS2_179") == 1 && player.DeckZone.Count(c => c.Card.Id == "CS2_142") == 1,
            "the two scanned cards that are not Mechs are back in the deck");
        var after = player.DeckZone.Select(c => c.Card.Id).ToArray();
        Check(!after.SequenceEqual(before.Skip(5)), $"the deck is shuffled after the scan: [{string.Join(',', after)}]");

        // 牌库不足 5 张、里面没有机械：不抽，牌库张数不变。
        game = NewGame("TSC_079");
        player = game.Player1;
        SetHand(game, player, "TSC_079");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_168");
        Play(game, "TSC_079");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 3 && player.Hero.Health == 30, "no Mech in a deck of three: nothing is drawn");
    }

    // 阳光汲取者莱妮莎（VAC_507，2/6）：潜行者游客。你的费用为 (2) 或以下的法术会施放两次。
    private static void SunsapperLynessa()
    {
        var game = LeagueCardsProof.NewGame(true, Copies("CS2_231", 10), Copies("CS2_231", 10), hand2: new[] { "CS1_130" });
        var player = game.Player1;
        var opponent = game.Player2;
        var senjin = Summon(game, "CS2_179");
        SetHand(game, player, "VAC_507");
        Play(game, "VAC_507");
        var lynessa = player.BoardZone.Single(m => m.Card.Id == "VAC_507");
        Check(Stats(lynessa) == "2/6", $"Sunsapper Lynessa is a 2/6: {Stats(lynessa)}");

        SetHand(game, player, "CS2_087", "CS2_024", "CS1_130", "CS2_023");
        Play(game, "CS2_087", senjin.Id);                            // 力量祝福，1 费：+3 攻击
        Check(senjin.AttackDamage == 9, $"the 1-cost spell resolves twice: 3 + 3 + 3 Attack is {senjin.AttackDamage}");

        var frostbolt = InHand(player, "CS2_024");
        Play(game, "CS2_024", opponent.Hero.Id);                     // 寒冰箭，2 费：3 点伤害并冻结
        Check(opponent.Hero.Health == 24 && opponent.Hero.IsFrozen, $"the 2-cost spell resolves twice on the same target: {opponent.Hero.Health} health, frozen {opponent.Hero.IsFrozen}");
        var casts = game.HistoryFacts.Query.Casts().Where(f => f.EntityId == frostbolt.Id && f.Outcome != HistoryCastOutcome.Started).ToArray();
        Check(casts.Length == 2 && casts.Count(f => f.CasterKind == HistoryCastKind.Player) == 1 && casts.Count(f => f.CasterKind == HistoryCastKind.Repeat) == 1,
            "the second resolution is the engine's repeat cast of the same spell");

        Play(game, "CS1_130", opponent.Hero.Id);                     // 神圣惩戒，1 费：2 点伤害
        Check(opponent.Hero.Health == 20, $"another 1-cost spell resolves twice: {opponent.Hero.Health} health");

        int hand = player.HandZone.Count, deck = player.DeckZone.Count;
        Play(game, "CS2_023");                                       // 奥术智慧，3 费：抽两张
        Check(player.HandZone.Count == hand - 1 + 2 && player.DeckZone.Count == deck - 2,
            $"the 3-cost spell resolves once: hand {player.HandZone.Count}, deck {player.DeckZone.Count}");

        // 费用被减到 2 的 3 费法术：也算。
        SetHand(game, player, "CS2_023", "CS2_168");
        var reduced = InHand(player, "CS2_023");
        CostRules.SetCostThisTurn((Playable)reduced, 2);
        hand = player.HandZone.Count; deck = player.DeckZone.Count;
        Play(game, "CS2_023");
        Check(Paid(player, "CS2_023") == 2 && player.HandZone.Count == hand - 1 + 4 && player.DeckZone.Count == deck - 4,
            $"a 3-cost spell that costs 2 resolves twice: paid {Paid(player, "CS2_023")}, hand {player.HandZone.Count}, deck {player.DeckZone.Count}");

        // 莱妮莎不在了：法术只结算一次。
        lynessa.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(lynessa.Zone.Type == Zone.GRAVEYARD, "Sunsapper Lynessa dies");
        SetHand(game, player, "CS1_130");
        Play(game, "CS1_130", opponent.Hero.Id);
        Check(opponent.Hero.Health == 18, $"with Sunsapper Lynessa gone the 1-cost spell resolves once: {opponent.Hero.Health} health");

        // 对手的法术不受影响。
        EndTurn(player);
        PlayAs(opponent, "CS1_130", player.Hero.Id);
        Check(player.Hero.Health == 28, $"the opponent's 1-cost spell resolves once: my hero {player.Hero.Health} health");
    }

    // 圣礼骑士（BAR_873，1/1）：战吼：抽一张神圣法术牌。
    private static void KnightOfAnointment()
    {
        var game = NewGame("BAR_873");
        var player = game.Player1;
        SetHand(game, player, "BAR_873");
        // 牌库顶 → 底：小精灵、火球术、神圣之光（唯一的神圣法术）、鱼人袭击者、寒冰箭。
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_089", "CS2_168", "CS2_024");
        Play(game, "BAR_873");
        Check(player.BoardZone.Single().Card.Id == "BAR_873" && Stats(player.BoardZone.Single()) == "1/1", "Knight of Anointment is a 1/1");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_089" }), $"a Holy spell is drawn from the deck, not the top card: hand [{string.Join(',', HandIds(player))}]");

        // 牌库里没有神圣法术：不抽。
        game = NewGame("BAR_873");
        player = game.Player1;
        SetHand(game, player, "BAR_873");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_024");
        Play(game, "BAR_873");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 3 && player.Hero.Health == 30, "no Holy spell in the deck: nothing is drawn, no fatigue");
    }

    // 石炉守备官（AV_343，3 费 3/1）：战吼：抽一张费用为 (3) 或以下的法术牌。本回合它的费用为 (0)。
    private static void StonehearthVindicator()
    {
        var game = NewGame("AV_343");
        var player = game.Player1;
        SetHand(game, player, "AV_343");
        // 牌库顶 → 底：小精灵、火球术（4）、变形术（4）、神圣之光（2）、鱼人袭击者。
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_022", "CS2_089", "CS2_168");
        Play(game, "AV_343");
        Check(player.BoardZone.Single().Card.Id == "AV_343" && Stats(player.BoardZone.Single()) == "3/1", "Stonehearth Vindicator is a 3/1");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_089" }), $"the only spell that costs 3 or less is drawn from the deck: hand [{string.Join(',', HandIds(player))}]");
        var light = InHand(player, "CS2_089");
        Check(light.Cost == 0, $"it costs 0 this turn: {light.Cost}");
        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId("CS2_231")));
        Play(game, "CS2_231");
        Check(light.Zone.Type == Zone.HAND && light.Cost == 0, "it still costs 0 later in the same turn");
        EndTurn(player);
        Check(light.Zone.Type == Zone.HAND && light.Cost == Cards.FromId("CS2_089").Cost, $"on the next turn it costs its printed cost again: {light.Cost}");

        // 3 费的法术也算。
        game = NewGame("AV_343");
        player = game.Player1;
        SetHand(game, player, "AV_343");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_023");
        Play(game, "AV_343");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_023" }) && InHand(player, "CS2_023").Cost == 0, "a 3-cost spell is drawn and costs 0");

        // 没有这样的法术：不抽。
        game = NewGame("AV_343");
        player = game.Player1;
        SetHand(game, player, "AV_343");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_022");
        Play(game, "AV_343");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 3, "no spell that costs 3 or less: nothing is drawn");
    }

    // 忙碌机器人（WORK_002，3/2 机械，2 费）：战吼：使你攻击力为 1 的随从获得 +1/+1。
    private static void BusyBot()
    {
        var game = NewGame("WORK_002");
        var player = game.Player1;
        var squire = Summon(game, "EX1_008");                        // 银色侍从，1/1 圣盾
        var raider = Summon(game, "CS2_168");                        // 2/1
        var theirs = Summon(game.Player2, "CS2_231");                // 小精灵 1/1
        Play(game, "WORK_002");
        var bot = player.BoardZone.Single(m => m.Card.Id == "WORK_002");
        Check(squire.AttackDamage == 2 && squire.Health == 2 && squire.HasDivineShield, $"a 1-Attack minion gets +1/+1: {Stats(squire)}");
        Check(raider.AttackDamage == 2 && raider.Health == 1, $"a minion with another Attack is not buffed: {Stats(raider)}");
        Check(theirs.AttackDamage == 1 && theirs.Health == 1, $"an enemy 1-Attack minion is not buffed: {Stats(theirs)}");
        Check(Stats(bot) == "3/2", $"Busy-Bot itself is not at 1 Attack: {Stats(bot)}");

        // 看的是当前的攻击力：3/5 被谦逊变成 1/5 之后也算。
        game = NewGame("WORK_002", "EX1_360");
        player = game.Player1;
        var humbled = Summon(game, "CS2_179");
        Play(game, "EX1_360", humbled.Id);                           // 谦逊：使一个随从的攻击力变为 1
        Check(humbled.AttackDamage == 1 && humbled.Health == 5, $"3/5 set to 1 Attack by Humility: {Stats(humbled)}");
        SetHand(game, player, "WORK_002");
        Play(game, "WORK_002");
        Check(humbled.AttackDamage == 2 && humbled.Health == 6, $"a minion whose current Attack is 1 gets +1/+1: {Stats(humbled)}");
    }

    // 神圣佳酿（VAC_916，1 费）：使一个角色获得圣盾。（还剩 3 杯！）——喝一口往手里放下一杯，共三杯。
    private static void DivineBrew()
    {
        Check(Cards.FromId("VAC_916").RequiresTarget, "Divine Brew needs a target");
        var game = NewGame("VAC_916");
        var player = game.Player1;
        SetHand(game, player, "VAC_916");
        var minion = Summon(game, "CS2_179");
        Play(game, "VAC_916", minion.Id);
        Check(minion.HasDivineShield && HandIds(player).SequenceEqual(new[] { "VAC_916t2" }),
            $"the first drink gives Divine Shield and puts the next one into the hand: [{string.Join(',', HandIds(player))}]");
        Play(game, "VAC_916t2", player.Hero.Id);
        Check(player.Hero.HasDivineShield && HandIds(player).SequenceEqual(new[] { "VAC_916t3" }),
            $"the second drink can target my hero and puts the last one into the hand: [{string.Join(',', HandIds(player))}]");
        var enemy = Summon(game.Player2, "CS2_168");
        Play(game, "VAC_916t3", enemy.Id);
        Check(enemy.HasDivineShield && player.HandZone.IsEmpty, "the last drink can target an enemy minion and adds nothing");
        Check(Cards.FromId("VAC_916t2").Cost == 1 && Cards.FromId("VAC_916t3").Cost == 1, "every drink costs 1");
    }

    // 荒芜之地的精魂（WW_337，3 费 3/4）：战吼：如果你的套牌里没有相同的牌，则获取一张永久的幻象牌。
    private static void SpiritOfTheBadlands()
    {
        // 牌表里有相同的牌：没有幻象。
        var game = LeagueCardsProof.NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10));
        var player = game.Player1;
        SetHand(game, player, "WW_337");
        Play(game, "WW_337");
        Check(player.HandZone.IsEmpty && player.BoardZone.Single().Card.Id == "WW_337", "with duplicates in the starting deck the battlecry gives nothing");

        // 牌表 10 张各不相同（一张随从森金持盾卫士，放在牌库底）。
        string[] spells = { "CS2_087", "CS2_089", "CS2_029", "CS2_024", "CS2_023", "CS2_093", "EX1_371", "CS2_004", "CS1_130" };
        game = LeagueCardsProof.NewGame(true, spells.Concat(new[] { "CS2_179" }).Select(Cards.FromId), Copies("CS2_168", 10));
        player = game.Player1;
        SetHand(game, player, "WW_337");
        DeckOfOnly(player, spells.Concat(new[] { "CS2_179" }).ToArray());
        Play(game, "WW_337");
        Check(HandIds(player).SequenceEqual(new[] { "WW_337t" }), $"with no duplicates in the starting deck the battlecry puts a Mirage into the hand: [{string.Join(',', HandIds(player))}]");
        Check(!player.Options().OfType<PlayCardTask>().Any(t => t.Source.Card.Id == "WW_337t"), "the Mirage itself is not a card to play");

        EndTurn(player);
        EndTurn(game.Player2);
        // 我的回合开始：先照常抽走牌库顶的 CS2_087，幻象再变形（牌库里唯一的随从是森金，结果是确定的）。
        Check(player.HandZone.Count == 2 && HandIds(player).Contains("CS2_087")
            && player.HandZone.Any(c => c is Minion && c.Card.Id == "CS2_179"),
            $"at the start of my next turn the Mirage becomes a copy of the deck's minion (and the turn draws a spell): [{string.Join(',', HandIds(player))}]");
        Check(player.HandZone.First(c => c is Minion).Cost == Cards.FromId("CS2_179").Cost, "it costs what that minion costs");

        Play(game, "CS2_179");
        Check(player.BoardZone.Any(m => m.Card.Id == "CS2_179" && m.AttackDamage == 3 && m.Health == 5), "the minion it became is played as that minion");
        Check(player.HandZone.Count == 2 && HandIds(player).Contains("WW_337t"),
            $"after it is played a Mirage is back in the hand (next to the spell drawn earlier): [{string.Join(',', HandIds(player))}]");

        // 幻象回手后下一回合开始再变形：变形用的是牌库那张随从的定义，牌库自己的森金实体不消耗，
        // 所以又变成一张森金（牌库里始终只有这一个随从，结果是确定的）。
        EndTurn(player);
        EndTurn(game.Player2);
        Check(player.HandZone.Select(c => c.Card.Id).SequenceEqual(new[] { "CS2_087", "CS2_179", "CS2_089" }),
            $"the Mirage is permanent: back after the play, it transforms again on the next turn start (the deck's own minion is not consumed): [{string.Join(',', HandIds(player))}]");

        // 牌库里没有随从：幻象原样留着。
        game = LeagueCardsProof.NewGame(true, spells.Select(Cards.FromId), Copies("CS2_168", 10));
        player = game.Player1;
        SetHand(game, player, "WW_337");
        DeckOfOnly(player, spells);
        Play(game, "WW_337");
        EndTurn(player);
        EndTurn(game.Player2);
        Check(player.HandZone.Count == 2 && HandIds(player).Contains("WW_337t") && player.HandZone.All(c => !(c is Minion)),
            $"with no minion in the deck the Mirage stays a Mirage (next to the card drawn on turn start): [{string.Join(',', HandIds(player))}]");
    }

    // 逝者之剑（BAR_875，2 费 1/2 武器）：在你的英雄攻击后，从你的牌库中施放一个奥秘。
    private static void SwordOfTheFallen()
    {
        var game = NewGame("BAR_875");
        var player = game.Player1;
        var opponent = game.Player2;
        // 牌库顶 → 底：鱼人袭击者、救赎、小精灵、忏悔、淡水鳄。
        DeckOfOnly(player, "CS2_168", "EX1_136", "CS2_231", "EX1_379", "CS2_120");
        Play(game, "BAR_875");
        Check(player.Hero.Weapon?.Card.Id == "BAR_875" && player.Hero.Weapon.AttackDamage == 1 && player.Hero.Weapon.Durability == 2,
            "Sword of the Fallen is a 1/2 weapon");
        Check(player.SecretZone.IsEmpty && player.DeckZone.Count == 5, "no Secret is cast before the hero attacks");
        Check(game.Process(HeroAttackTask.Any(player, opponent.Hero)), "the hero attacks");
        Check(opponent.Hero.Health == 29 && player.SecretZone.Count == 1, "after the attack a Secret is cast from the deck");
        string first = player.SecretZone[0].Card.Id;
        Check(first == "EX1_136" || first == "EX1_379", $"it is one of the two Secrets in the deck: {first}");
        Check(!player.DeckZone.Any(c => c.Card.Id == first) && player.DeckZone.Count == 4, "the cast Secret left the deck");
        Check(game.HistoryFacts.Query.Casts().Any(f => f.ControllerId == player.Id && f.Definition.ReadDefinition().Id == first
            && f.CasterKind == HistoryCastKind.Effect && f.Outcome != HistoryCastOutcome.Started), "it is a cast, not a play");

        // 下一回合再攻击：施放另一张；两刀之后武器用完。
        EndTurn(player);
        EndTurn(opponent);
        Check(game.Process(HeroAttackTask.Any(player, opponent.Hero)), "the hero attacks again on a later turn");
        // 回合开始先抽走牌库顶的 CS2_168，再打奥秘：牌库剩 2。
        Check(player.SecretZone.Count == 2 && player.SecretZone[1].Card.Id != first && player.DeckZone.Count == 2
            && !player.DeckZone.Any(c => c.Card.IsSecret),
            "the second attack casts the other Secret of the deck (the turn-start draw took the top spell-free card first)");
        Check(player.Hero.Weapon == null, "the weapon is used up after two attacks");

        // 已经在场的同名奥秘不再施放。
        game = NewGame("BAR_875", "EX1_136");
        player = game.Player1;
        opponent = game.Player2;
        DeckOfOnly(player, "CS2_168", "EX1_136", "EX1_379", "CS2_231", "CS2_120");
        Play(game, "EX1_136");                                       // 救赎从手里打出
        Play(game, "BAR_875");
        Check(game.Process(HeroAttackTask.Any(player, opponent.Hero)), "the hero attacks");
        Check(player.SecretZone.Select(s => s.Card.Id).OrderBy(id => id).SequenceEqual(new[] { "EX1_136", "EX1_379" }),
            $"a Secret already in play is not cast again: [{string.Join(',', player.SecretZone.Select(s => s.Card.Id))}]");

        // 牌库里没有奥秘：什么都不施放。
        game = NewGame("BAR_875");
        player = game.Player1;
        DeckOfOnly(player, "CS2_168", "CS2_231", "CS2_120");
        Play(game, "BAR_875");
        Check(game.Process(HeroAttackTask.Any(player, game.Player2.Hero)), "the hero attacks");
        Check(player.SecretZone.IsEmpty && player.DeckZone.Count == 3, "no Secret in the deck: nothing is cast");

        // 奥秘区满了：也什么都不施放。
        game = NewGame("BAR_875");
        player = game.Player1;
        foreach (string id in new[] { "EX1_136", "EX1_379", "EX1_130", "FP1_020", "EX1_132" })
            player.SecretZone.Add((Spell)Entity.FromCard(player, Cards.FromId(id)));
        DeckOfOnly(player, "CS2_168", "EX1_136", "EX1_379", "CS2_231", "CS2_120");
        Play(game, "BAR_875");
        Check(game.Process(HeroAttackTask.Any(player, game.Player2.Hero)), "the hero attacks");
        Check(player.SecretZone.Count == 5 && player.DeckZone.Count == 5, "a full Secret zone: nothing is cast, the deck is unchanged");
    }

    // 古神在上（DMF_236，1 费奥秘）：当你的对手施放一个法术时，其改为随机施放一个法力值消耗相同的法术。
    private static void OhMyYogg()
    {
        // 小随机池：只有奥术智慧（CS2_023，3 费）和火球术（CS2_029，4 费）两张法术，替换成哪一张是确定的。
        var tiny = new OfflinePoolManifest(OfflinePoolManifest.League, Array.Empty<OfflinePoolPolicy.Member>(), new[] {
            new OfflinePoolPolicy.Member(Cards.FromId("CS2_023"), "Past"),
            new OfflinePoolPolicy.Member(Cards.FromId("CS2_029"), "Past") });
        foreach (var (original, replaced) in new[] { ("CS2_026", "CS2_023"), ("CS2_093", "CS2_023"), ("EX1_570", "CS2_029") })
        {
            foreach (bool withSecret in new[] { true, false })
            {
                var game = new Game(new GameConfig {
                    RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
                    FormatType = FormatType.FT_WILD, WildLeague = true, ReplayPools = tiny,
                    Player1StartingHand = new List<string> { "DMF_236" }, Player1Deck = Copies("CS2_168", 10).ToList(),
                    Player2StartingHand = new List<string> { original }, Player2Deck = Copies("CS2_168", 10).ToList() });
                game.StartGame();
                var player = game.Player1;
                var opponent = game.Player2;
                var mine = Summon(game, "CS2_179");               // 3/5
                if (withSecret) Play(game, "DMF_236");
                Check(player.SecretZone.Count == (withSecret ? 1 : 0), "the Secret is in play only when it was played");
                EndTurn(player);                                   // 奥秘只在对手的回合生效
                int hand = opponent.HandZone.Count, deck = opponent.DeckZone.Count;
                PlayAs(opponent, original);                        // 冰霜新星、奉献均三费，撕咬四费。
                var casts = game.HistoryFacts.Query.Casts().Where(f => f.Outcome != HistoryCastOutcome.Started).ToArray();
                var own = casts.Where(f => f.ControllerId == opponent.Id && f.Definition.ReadDefinition().Id == original).ToArray();
                Check(own.Length == 1, $"{original} is cast once: {own.Length} records");
                var instead = casts.Where(f => f.CasterKind == HistoryCastKind.Effect && f.ControllerId == opponent.Id).ToArray();
                if (withSecret)
                {
                    Check(own[0].Outcome == HistoryCastOutcome.Countered, $"{original} does not resolve: it is countered");
                    Check(instead.Length == 1 && instead[0].Definition.ReadDefinition().Id == replaced && instead[0].Outcome == HistoryCastOutcome.Completed,
                        $"the opponent instead casts a random spell of the same Cost, here {replaced}: [{string.Join(", ", instead.Select(f => f.Definition.ReadDefinition().Id))}]");
                    Check(player.SecretZone.IsEmpty && player.GraveyardZone.Any(c => c.Card.Id == "DMF_236"), "the Secret is revealed and used up");
                    if (replaced == "CS2_023")
                        Check(!mine.IsFrozen && mine.Health == 5 && player.Hero.Health == 30 && opponent.HandZone.Count == hand - 1 + 2 && opponent.DeckZone.Count == deck - 2,
                            $"{original} did not resolve and Arcane Intellect drew 2: hand {opponent.HandZone.Count}, deck {opponent.DeckZone.Count}");
                    else
                        Check(opponent.Hero.Armor == 0 && (player.Hero.Health == 30 || player.Hero.Health == 24), $"Bite gave no Armor, Fireball may hit my hero for 6: {player.Hero.Health}");
                }
                else
                {
                    Check(own[0].Outcome == HistoryCastOutcome.Completed && instead.Length == 0, "without the Secret the spell resolves normally");
                    if (original == "CS2_026") Check(mine.IsFrozen, "Frost Nova freezes my minion");
                    else if (original == "EX1_570") Check(opponent.Hero.Armor == 4, "Bite grants four Armor");
                    else Check(mine.Health == 3 && player.Hero.Health == 28, $"Consecration deals 2 to my hero and minion: {Stats(mine)}, hero {player.Hero.Health}");
                }
            }
        }

        // 联赛的随机池：换成的仍是费用相同的法术。
        var league = LeagueCardsProof.NewGame(true, Copies("CS2_168", 10), Copies("CS2_168", 10), hand1: new[] { "DMF_236" }, hand2: new[] { "CS2_026" });
        var me = league.Player1;
        var foe = league.Player2;
        Summon(league, "CS2_179");
        Play(league, "DMF_236");
        EndTurn(me);
        int cost = Cards.FromId("CS2_026").Cost;
        PlayAs(foe, "CS2_026");
        var facts = league.HistoryFacts.Query.Casts().Where(f => f.Outcome != HistoryCastOutcome.Started).ToArray();
        Check(facts.Any(f => f.ControllerId == foe.Id && f.Definition.ReadDefinition().Id == "CS2_026" && f.Outcome == HistoryCastOutcome.Countered),
            "in a league game Frost Nova is countered as well");
        var random = facts.FirstOrDefault(f => f.CasterKind == HistoryCastKind.Effect && f.ControllerId == foe.Id);
        Check(random != null && random.Definition.ReadDefinition().Id != "CS2_026" && random.Definition.ReadDefinition().Type == CardType.SPELL
            && random.Definition.ReadDefinition().Cost == cost,
            $"the opponent instead casts a spell of the same Cost from the league pool: {random?.Definition.ReadDefinition().Id}");
        Check(me.SecretZone.IsEmpty && me.GraveyardZone.Any(c => c.Card.Id == "DMF_236"), "the Secret is used up");
    }

    // 放克鱼人（ETC_337，2/2 鱼人，3 费）：圣盾。你的具有圣盾的随从拥有 +2 攻击力。
    private static void Funkfin()
    {
        var game = NewGame("ETC_337");
        var player = game.Player1;
        var squire = Summon(game, "EX1_008");                        // 1/1 圣盾
        var raider = Summon(game, "CS2_168");                        // 2/1
        var theirs = Summon(game.Player2, "GVG_058");                // 护盾小机器人 2/2 圣盾
        Play(game, "ETC_337");
        var fin = player.BoardZone.Single(m => m.Card.Id == "ETC_337");
        Check(Stats(fin) == "4/2" && fin.HasDivineShield, $"Funkfin counts itself: 2/2 with Divine Shield becomes {Stats(fin)}");
        Check(squire.AttackDamage == 3 && squire.Health == 1, $"another friendly minion with Divine Shield gets +2 Attack: {Stats(squire)}");
        Check(raider.AttackDamage == 2, $"a friendly minion without Divine Shield gets nothing: {Stats(raider)}");
        Check(theirs.AttackDamage == 2, $"an enemy minion with Divine Shield gets nothing: {Stats(theirs)}");

        // 圣盾没了，加成跟着没了。
        squire.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(player, squire, theirs)), "Argent Squire attacks Shielded Minibot");
        Check(!squire.HasDivineShield && squire.AttackDamage == 1 && squire.Zone.Type == Zone.PLAY, $"its shield is gone and so is the bonus: {Stats(squire)}");

        // 后来获得圣盾的随从也加。
        SetHand(game, player, "EX1_371");
        Play(game, "EX1_371", raider.Id);                            // 保护之手：使一个随从获得圣盾
        Check(raider.HasDivineShield && raider.AttackDamage == 4, $"a minion that gains Divine Shield gets +2 Attack: {Stats(raider)}");

        // 放克鱼人不在了：加成消失。
        fin.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(fin.Zone.Type == Zone.GRAVEYARD && raider.AttackDamage == 2 && raider.HasDivineShield, $"the bonus needs Funkfin in play: {Stats(raider)}");
    }

    // 血色士兵（RLK_921，2/1，1 费）：圣盾。战吼：对你的英雄造成 2 点伤害。
    private static void SanguineSoldier()
    {
        var game = NewGame("RLK_921");
        var player = game.Player1;
        Play(game, "RLK_921");
        var soldier = player.BoardZone.Single();
        Check(Stats(soldier) == "2/1" && soldier.HasDivineShield, $"Sanguine Soldier is a 2/1 with Divine Shield: {Stats(soldier)}");
        Check(player.Hero.Health == 28 && game.Player2.Hero.Health == 30, $"its battlecry deals 2 damage to my hero only: {player.Hero.Health}");
    }

    // 血骑士领袖莉亚德琳（RLK_924，3/2，2 费）：在你召唤攻击力小于本随从的随从后，使其获得圣盾和突袭。
    private static void BloodMatriarchLiadrin()
    {
        var game = LeagueCardsProof.NewGame(true, Copies("CS2_231", 10), Copies("CS2_231", 10),
            hand1: new[] { "RLK_924" }, hand2: new[] { "CS2_168" });
        var player = game.Player1;
        var opponent = game.Player2;
        var enemy = Summon(opponent, "CS2_120");                     // 2/2
        Play(game, "RLK_924");
        var liadrin = player.BoardZone.Single(m => m.Card.Id == "RLK_924");
        Check(Stats(liadrin) == "3/2", $"Blood Matriarch Liadrin is a 3/2: {Stats(liadrin)}");

        SetHand(game, player, "CS2_168", "CS2_179", "CS2_087", "CS2_172");
        Play(game, "CS2_168");                                       // 2/1：攻击力 2 < 3
        var raider = player.BoardZone.Single(m => m.Card.Id == "CS2_168");
        Check(raider.HasDivineShield && raider.IsRush && !raider.IsExhausted, "a minion with less Attack gets Divine Shield and Rush");
        Check(game.Process(MinionAttackTask.Any(player, raider, enemy)), "so it can attack a minion on the turn it was summoned");
        // 对手是 2/3 的河流鳄：2 点伤害打不死它，但圣盾把反击吃掉了，歹徒自己剩 1 血。
        Check(enemy.Zone.Type == Zone.PLAY && enemy.Health == 1 && raider.Zone.Type == Zone.PLAY && raider.Health == 1
            && !raider.HasDivineShield,
            "its Divine Shield absorbs the counterattack: both survive the trade with the 2/3 crocolisk, the shield is spent");

        Play(game, "CS2_179");                                       // 3/5：攻击力 3，不小于 3
        var senjin = player.BoardZone.Single(m => m.Card.Id == "CS2_179");
        Check(!senjin.HasDivineShield && !senjin.IsRush && senjin.IsExhausted, "a minion with as much Attack gets nothing");

        Play(game, "CS2_087", liadrin.Id);                           // 莉亚德琳 +3 攻击 → 6
        Check(liadrin.AttackDamage == 6, $"Liadrin's Attack is now {liadrin.AttackDamage}");
        Play(game, "CS2_172");                                       // 血沼猛龙 3/2：3 < 6
        var raptor = player.BoardZone.Single(m => m.Card.Id == "CS2_172");
        Check(raptor.HasDivineShield && raptor.IsRush, $"the comparison uses Liadrin's current Attack: the 3/2 gets Divine Shield and Rush");

        // 对手召唤的随从不受影响。
        EndTurn(player);
        PlayAs(opponent, "CS2_168");
        Check(!opponent.BoardZone.Single(m => m.Card.Id == "CS2_168").HasDivineShield, "the opponent's minions are not affected");
    }

    // 华饰艺术家（TOY_882，2/3，3 费）：战吼：抽一张圣盾随从牌和一张光环牌。
    private static void TrinketArtist()
    {
        var game = NewGame("TOY_882");
        var player = game.Player1;
        SetHand(game, player, "TOY_882");
        // 牌库顶 → 底：小精灵、火球术、团队领袖（光环牌）、森金持盾卫士、银色侍从（圣盾随从）、鱼人袭击者。
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_122", "CS2_179", "EX1_008", "CS2_168");
        Play(game, "TOY_882");
        Check(player.BoardZone.Single().Card.Id == "TOY_882" && Stats(player.BoardZone.Single()) == "2/3", "Trinket Artist is a 2/3");
        Check(HandIds(player).SequenceEqual(new[] { "EX1_008", "CS2_122" }),
            $"a Divine Shield minion is drawn, then an Aura card: hand [{string.Join(',', HandIds(player))}]");
        Check(player.DeckZone.Count == 4, "two cards left the deck");

        // 牌库里没有圣盾随从：只抽光环牌。
        game = NewGame("TOY_882");
        player = game.Player1;
        SetHand(game, player, "TOY_882");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_122", "CS2_179", "CS2_168");
        Play(game, "TOY_882");
        Check(HandIds(player).SequenceEqual(new[] { "CS2_122" }) && player.DeckZone.Count == 4, "no Divine Shield minion in the deck: only the Aura is drawn");

        // 两样都没有：不抽。
        game = NewGame("TOY_882");
        player = game.Player1;
        SetHand(game, player, "TOY_882");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_179", "CS2_168");
        Play(game, "TOY_882");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 4 && player.Hero.Health == 30, "neither in the deck: nothing is drawn");
    }

    // 威猛银翼巨龙（WW_344，2 费 2/1）：圣盾。亡语：抽一张神圣法术牌。
    private static void HiHoSilverwing()
    {
        var game = NewGame("WW_344");
        var player = game.Player1;
        SetHand(game, player, "WW_344");
        // 牌库顶 → 底：小精灵、火球术、神圣之光（唯一的神圣法术）、鱼人袭击者。
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_089", "CS2_168");
        Play(game, "WW_344");
        var wing = player.BoardZone.Single();
        Check(Stats(wing) == "2/1" && wing.HasDivineShield, $"Hi Ho Silverwing is a 2/1 with Divine Shield: {Stats(wing)}");
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 4, "nothing is drawn while it lives");
        wing.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(wing.Zone.Type == Zone.GRAVEYARD && HandIds(player).SequenceEqual(new[] { "CS2_089" }),
            $"its deathrattle draws a Holy spell from the deck: hand [{string.Join(',', HandIds(player))}]");

        // 牌库里没有神圣法术：不抽。
        game = NewGame("WW_344");
        player = game.Player1;
        SetHand(game, player, "WW_344");
        DeckOfOnly(player, "CS2_231", "CS2_029", "CS2_168");
        Play(game, "WW_344");
        player.BoardZone.Single().Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.IsEmpty && player.DeckZone.Count == 3 && player.Hero.Health == 30, "no Holy spell in the deck: nothing is drawn");
    }

    // ---------- 冒烟局 ----------

    // 这一批的 21 张牌各一张加 9 张填充牌组成牌表，两边同一副，贪心对贪心、先手轮流。每局都要打完、没有异常、
    // 有一边赢（或者平局），每一步之后不变量成立，这一批每种牌至少被打出过一次。
    private static void Smoke()
    {
        var counts = new Dictionary<int, int>();
        foreach (string id in Batch.Concat(Filler))
            counts[Cards.FromId(id).AssetId] = counts.GetValueOrDefault(Cards.FromId(id).AssetId) + 1;
        var code = DeckSerializer.Serialize(new Deck {
            HeroDbfId = Cards.FromId("HERO_04").AssetId, CardDbfIds = counts, Format = FormatType.FT_WILD }, false);
        var deck = DeckList.FromCode(code, "paladin-batch-14", "Paladin batch 14");
        Check(deck.Cards.Count == 30 && Batch.All(id => deck.Cards.Count(card => card.Id == id) == 1),
            $"the smoke deck holds the 21 cards of the batch once each and 9 fillers: {deck.Cards.Count} cards");

        var played = new Dictionary<string, int>();
        int[] outcome = new int[3];   // 下标是赢家（1、2），平局记在 0
        var clock = Stopwatch.StartNew();
        for (int seed = 1; seed <= Seeds; seed++)
        {
            var spec = new GameSpec(deck, deck, Seed: seed, FirstPlayer: seed % 2 == 1 ? 1 : 2);
            var result = Runner.Play(spec, Policies.Create("greedy", seed * 2), Policies.Create("greedy", seed * 2 + 1),
                (game, task, step) => {
                    if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                        played[task.Source.Card.Id] = played.GetValueOrDefault(task.Source.Card.Id) + 1;
                }, check: true);
            Check(result.Finished, $"greedy mirror, seed {seed} did not finish: {result.Error}");
            Check(result.Tied || result.Winner == 1 || result.Winner == 2, $"greedy mirror, seed {seed} finished without a result: {result.Error}");
            outcome[result.Winner]++;
        }
        clock.Stop();
        Console.WriteLine($"  paladin batch mirror, {Seeds} greedy games: player 1 won {outcome[1]}, player 2 won {outcome[2]}, tied {outcome[0]}"
            + $" in {clock.Elapsed.TotalSeconds:F1} s");
        var never = Batch.Where(id => !played.ContainsKey(id)).ToArray();
        Check(never.Length == 0, $"never played in {Seeds} mirror games: {string.Join(", ", never)}");
        int fewest = Batch.Min(id => played[id]);
        Console.WriteLine($"  every card of the batch was played; the least played one was played {fewest} times");
    }
}
