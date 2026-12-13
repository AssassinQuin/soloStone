using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 死亡骑士这一批（batch-18-deathknight，21 张卡）的行为，清单是 .superpowers/survey/batch-18-deathknight.tsv。
// 21 张都写了行为；残骸相关的检查在对局里开 EnableCorpses（冒烟局走模拟器的 Runner，不开残骸，花残骸的那一段照
// 现实里没有残骸的样子走）。召唤物 NX2_036t 的数值跟卡表定义（5/5），卡面文本写 4/5，差异记录在这张卡的段落里。
// 每张写了行为的卡一段检查，按文本钉数值、目标和触发时机；末尾是冒烟局：双方的牌表由这一批能打出的牌加填充牌组成。
// 一段里有一条检查不成立，这一段就地停住，记下说明，其余各段照跑；最后一起报出来。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueDeathknightProof
{
    private const int DeathKnightHero = 78065;   // HERO_11

    // 这一批 21 张都要在冒烟局里至少被打出一次。
    private static readonly string[] Behaved = {
        "JAM_006", "DEEP_017", "LEG_RLK_071", "TOY_826", "LEG_RLK_715", "RLK_051", "NX2_036", "VAC_437",
        "LEG_RLK_125", "LEG_RLK_082", "RLK_018", "RLK_035", "RLK_516", "RLK_706", "RLK_730", "RLK_741",
        "TOY_823", "TTN_850", "VAC_514", "WW_373", "YOG_511" };
    private static readonly string[] Fillers = { "CS2_168", "CS2_179", "CS2_121", "CS2_146", "CS2_024", "CS2_029" };

    private static readonly List<string> Failures = new List<string>();

    [GroupProof("league-deathknight")]
    internal static void Run()
    {
        ColdFeet();
        MiningCasualties();
        Patchwerk();
        ThreadsOfDespair();
        Runeforging();
        VampiricBlood();
        ConstructQuarter();
        Buttons();
        Obliterate();
        DeathbringerSaurfang();
        PlagueStrike();
        CorpseExplosion();
        BoneBreaker();
        AlexandrosMograine();
        BloodBoil();
        Soulstealer();
        RainbowSeamstress();
        Helya();
        DreadhoundHandler();
        ReskaThePitBoss();
        RunesOfDarkness();
        GhoulCharge();
        Smoke();
        Proof.Check(Failures.Count == 0, string.Join(" || ", Failures));
        Console.WriteLine("PASS league deathknight: 21 Death Knight cards behave by their text; Corpse spends"
            + " follow CorpseRules under EnableCorpses, infect ticks and the Rest-of-game trigger fire at the right"
            + " turn ends, plagues cast when drawn and stay unending under Helya, and the smoke decks finish greedy"
            + " games with the invariants holding and every card played");
    }

    private static void Scenario(string name, Action body)
    {
        try { body(); }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // 断言抛的是裸 Exception；别的异常是跑出来的，带上出事的那几帧，好找。
            bool assertion = error.GetType() == typeof(Exception);
            Failures.Add(name + ": " + error.Message + (assertion ? "" : " @ " + Where(error)));
        }
    }

    private static string Where(Exception error) => string.Join(" <- ", (error.StackTrace ?? "").Split('\n')
        .Select(line => line.Trim()).Where(line => line.StartsWith("at ", StringComparison.Ordinal))
        .Select(line => line.Length > 120 ? line.Substring(0, 120) : line).Take(6));

    private static void Check(bool value, string message) => Proof.Check(value, message);

    // ---------------------------------------------------------------- 帮助函数

    private static IEnumerable<Card> Copies(string id, int count) => Enumerable.Repeat(Cards.FromId(id), count);

    private static string[] HandIds(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();

    private static IPlayable InHand(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id);

    // 和 LeagueCardsProof 的对局一样：固定种子、不洗牌、狂野格式、联赛卡；这一批的检查另开残骸（EnableCorpses）。
    private static Game NewGame(IEnumerable<Card> deck1, IEnumerable<Card> deck2,
        IEnumerable<string> hand1 = null, IEnumerable<string> hand2 = null)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, EnableCorpses = true,
            Player1StartingHand = hand1?.ToList(), Player1Deck = deck1.ToList(),
            Player2StartingHand = hand2?.ToList(), Player2Deck = deck2.ToList() });
        game.StartGame();
        return game;
    }

    // 把 player 的手牌换成 ids（从左到右）。原来手里的牌（开局发到的）挪到牌库底，牌库顶的顺序不变。
    private static void SetHand(Game game, Controller player, params string[] ids)
    {
        foreach (var card in player.HandZone.ToArray())
            player.DeckZone.Add(player.HandZone.Remove(card), 0);
        foreach (var id in ids)
            Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(id)));
    }

    // 往 player 的牌库顶上依次放 ids：先放的在下面，最后放的在最上面（下一次抽牌抽到它）。
    private static void PutOnTop(Controller player, params string[] idsBottomUp)
    {
        foreach (var id in idsBottomUp)
            Entity.FromCard(player, Cards.FromId(id), new EntityData { [GameTag.ZONE] = (int)Zone.DECK }, player.DeckZone);
    }

    // 直接放进某一方玩家的战场，写法同 LeagueCardsProof.Summon。
    private static Minion Summon(Game game, string id) => Summon(game.Player1, id);

    private static Minion Summon(Controller owner, string id)
    {
        var game = owner.Game;
        var minion = (Minion)Entity.FromCard(owner, Cards.FromId(id));
        Generic.SummonBlock(game, minion, -1, null);
        game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    // 杀法和引擎一样：标 ToBeDestroyed，走完整的死亡结算（亡语、残骸、复生都照发）。
    private static void Kill(Minion minion) => Kill(minion.Game, minion);

    private static void Kill(Game game, Minion minion)
    {
        minion.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
    }

    // 从一号玩家手里打出 id；target 是目标实体的编号，-1 表示无目标。法力照 LeagueCardsProof.Play 顶满。
    private static void Play(Game game, string id, int target = -1)
    {
        var player = game.Player1;
        var source = player.HandZone.First(c => c.Card.Id == id);
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        var task = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == source.Id && (target < 0 ? t.Target == null : t.Target?.Id == target));
        Check(task != null, "legal play missing: " + id);
        Check(game.Process(task), "legal play rejected: " + id);
    }

    // 激活一个地标，法力先顶满（激活有花费，照打出的做法）。
    private static void Activate(Controller player, BoardObject location, IPlayable target = null)
    {
        player.BaseMana = 10; player.UsedMana = 0; player.TemporaryMana = 0;
        Check(player.Game.Process(new ActivateLocationTask(player, location, target)),
            "activating the location is accepted");
    }

    private static void EndTurn(Game game, Controller player)
    {
        Check(game.Process(EndTurnTask.Any(player)), "end turn is accepted");
    }

    // ---------------------------------------------------------------- 各卡检查

    // JAM_006：对手手牌里的随从牌 +5 费，法术不变；对手回合结束恢复。
    private static void ColdFeet()
    {
        Scenario("JAM_006", () => {
            var game = NewGame(Copies("CS2_179", 10), Copies("CS2_179", 10));
            SetHand(game, game.Player1, "JAM_006");
            SetHand(game, game.Player2, "CS2_179", "CS2_024");
            Play(game, "JAM_006");
            var minionCard = InHand(game.Player2, "CS2_179");
            var spellCard = InHand(game.Player2, "CS2_024");
            Check(minionCard.Cost == minionCard.Card.Cost + 5,
                $"enemy minion card costs 5 more right away: {minionCard.Cost} over {minionCard.Card.Cost}");
            Check(spellCard.Cost == spellCard.Card.Cost, "enemy spell card keeps its cost");
            EndTurn(game, game.Player1);
            Check(InHand(game.Player2, "CS2_179").Cost == minionCard.Card.Cost + 5, "the increase holds through the enemy turn");
            EndTurn(game, game.Player2);
            Check(InHand(game.Player2, "CS2_179").Cost == minionCard.Card.Cost,
                $"the increase ends with the enemy turn: {InHand(game.Player2, "CS2_179").Cost}");
        });
    }

    // DEEP_017：两个白银之手新兵都带亡语；新兵死亡召唤 1/1 冲锋食尸鬼，它在我回合结束死亡。
    private static void MiningCasualties()
    {
        Scenario("DEEP_017", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "DEEP_017");
            Play(game, "DEEP_017");
            var recruits = game.Player1.BoardZone.Where(m => m.Card.Id == "CS2_101t").ToArray();
            Check(recruits.Length == 2, $"two Silver Hand Recruits are summoned: {game.Player1.BoardZone.Count} minions");
            Check(recruits.All(m => m.HasDeathrattle), "both recruits carry the Deathrattle");
            Kill(game, recruits[0]);
            var ghoul = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "HERO_11bpt");
            Check(ghoul != null && ghoul.AttackDamage == 1 && ghoul.Health == 1, "the dying recruit summons a 1/1 Frail Ghoul");
            EndTurn(game, game.Player1);
            Check(ghoul.Zone.Type == Zone.GRAVEYARD, "the Frail Ghoul dies at the end of its controller's turn");
        });

        // 2026-12-12 扫描这一副牌表（种子 192）：战场满了还硬召唤，引擎抛 ZoneException，对局没打完。
        // 剩一个格子时只召唤一个新兵；场满时什么都不召唤。两种都不抛异常。
        Scenario("DEEP_017 one slot left", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            for (int i = 0; i < 6; i++) Summon(game, "CS2_101t");
            SetHand(game, game.Player1, "DEEP_017");
            Play(game, "DEEP_017");
            int recruits = game.Player1.BoardZone.Count(m => m.HasDeathrattle);
            Check(game.Player1.BoardZone.Count == 7 && recruits == 1,
                $"with one slot left one Recruit is summoned and carries the Deathrattle: {game.Player1.BoardZone.Count} minions, {recruits} with a Deathrattle");
        });
        Scenario("DEEP_017 full board", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            for (int i = 0; i < 7; i++) Summon(game, "CS2_101t");
            SetHand(game, game.Player1, "DEEP_017");
            Play(game, "DEEP_017");
            Check(game.Player1.BoardZone.Count == 7 && game.Player1.BoardZone.All(m => !m.HasDeathrattle),
                $"with a full board nothing is summoned: {game.Player1.BoardZone.Count} minions");
        });
    }

    // LEG_RLK_071：对手战场、手牌、牌库里各一个随被消灭。
    private static void Patchwerk()
    {
        Scenario("LEG_RLK_071", () => {
            var game = NewGame(Copies("CS2_179", 10), Copies("CS2_179", 10));
            SetHand(game, game.Player1, "LEG_RLK_071");
            SetHand(game, game.Player2, "CS2_179", "CS2_024");
            var onBoard = Summon(game.Player2, "CS2_179");
            int deckCount = game.Player2.DeckZone.Count;
            Play(game, "LEG_RLK_071");
            Check(onBoard.Zone.Type == Zone.GRAVEYARD, "the enemy battlefield minion is destroyed");
            Check(HandIds(game.Player2).SequenceEqual(new[] { "CS2_024" }),
                $"the minion in the enemy hand is destroyed: hand [{string.Join(',', HandIds(game.Player2))}]");
            Check(game.Player2.DeckZone.Count == deckCount - 1,
                $"a minion in the enemy deck is destroyed: deck {game.Player2.DeckZone.Count}, was {deckCount}");
        });
    }

    // TOY_826：所有随从获得亡语；一个随从死亡，其余随从各吃 1 点。
    private static void ThreadsOfDespair()
    {
        Scenario("TOY_826", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "TOY_826");
            var mine = Summon(game, "CS2_179");
            var theirs = Summon(game.Player2, "CS2_179");
            Play(game, "TOY_826");
            Check(mine.HasDeathrattle && theirs.HasDeathrattle, "minions on both sides gain the Deathrattle");
            Kill(game, mine);
            Check(theirs.Health == 4, $"the granted Deathrattle deals 1 to all minions: enemy minion at {theirs.Health}");
        });
    }

    // LEG_RLK_715：抽一张武器；有残骸就花一份、武器 -1 费；没残骸照价。
    private static void Runeforging()
    {
        Scenario("LEG_RLK_715", () => {
            var deck = new List<Card> { Cards.FromId("CS2_106") };
            deck.AddRange(Copies("CS2_168", 9));
            var game = NewGame(deck, Copies("CS2_168", 10));
            SetHand(game, game.Player1, "LEG_RLK_715");
            CorpseRules.Gain(game.Player1, 1);
            Play(game, "LEG_RLK_715");
            var weapon = InHand(game.Player1, "CS2_106");
            Check(weapon.Cost == 2, $"the drawn weapon costs 1 less after spending a Corpse: {weapon.Cost}");
            Check(CorpseRules.Available(game.Player1) == 0, "one Corpse was spent");

            game = NewGame(deck, Copies("CS2_168", 10));
            SetHand(game, game.Player1, "LEG_RLK_715");
            Play(game, "LEG_RLK_715");
            Check(InHand(game.Player1, "CS2_106").Cost == 3, "without a Corpse the weapon keeps its cost");
        });
    }

    // RLK_051：英雄 +5 生命；有 3 份残骸再加 5 点并抽一张。
    private static void VampiricBlood()
    {
        Scenario("RLK_051", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_051");
            game.Player1.Hero.Damage = 5;
            Play(game, "RLK_051");
            Check(game.Player1.Hero.Health == 30, $"the hero gains 5 Health: {game.Player1.Hero.Health}");
            Check(game.Player1.HandZone.Count == 0, "without Corpses there is no draw");

            game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_051");
            game.Player1.Hero.Damage = 5;
            CorpseRules.Gain(game.Player1, 3);
            Play(game, "RLK_051");
            Check(game.Player1.Hero.Health == 35, $"spending 3 Corpses grants 5 more Health: {game.Player1.Hero.Health}");
            Check(game.Player1.HandZone.Count == 1, "spending 3 Corpses draws a card");
            Check(CorpseRules.Available(game.Player1) == 0, "three Corpses were spent");
        });
    }

    // NX2_036：地标激活，销毁友方随从，召唤突袭亡灵（数值跟卡表定义 5/5；卡面文本写 4/5）。
    private static void ConstructQuarter()
    {
        Scenario("NX2_036", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "NX2_036");
            Play(game, "NX2_036");
            var location = game.Player1.BoardZone.GetLocations().Single(l => l.Card.Id == "NX2_036");
            var victim = Summon(game, "CS2_168");
            Activate(game.Player1, location, victim);
            Check(victim.Zone.Type == Zone.GRAVEYARD, "the friendly minion is destroyed");
            var undead = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "NX2_036t");
            Check(undead != null, "an Undead is summoned");
            Check(undead.AttackDamage == undead.Card.ATK && undead.Health == undead.Card.Health
                    && undead.Card[GameTag.RUSH] == 1,
                $"the Undead carries the definition stats {undead.Card.ATK}/{undead.Card.Health} with Rush"
                + " (the card text says 4/5, the card table definition 5/5)");
        });
    }

    // VAC_437：牌库里每个派系的法术各抽一张。
    private static void Buttons()
    {
        Scenario("VAC_437", () => {
            var deck = new List<Card> { Cards.FromId("CS2_029"), Cards.FromId("CS2_024") };
            deck.AddRange(Copies("CS2_168", 8));
            var game = NewGame(deck, Copies("CS2_168", 10));
            SetHand(game, game.Player1, "VAC_437");
            Play(game, "VAC_437");
            var hand = HandIds(game.Player1).OrderBy(id => id).ToArray();
            Check(hand.SequenceEqual(new[] { "CS2_024", "CS2_029" }),
                $"one spell of each spell school is drawn: hand [{string.Join(',', hand)}]");
        });
    }

    // LEG_RLK_125：目标随从消灭，自己的英雄吃 3 点。
    private static void Obliterate()
    {
        Scenario("LEG_RLK_125", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "LEG_RLK_125");
            var minion = Summon(game.Player2, "CS2_179");
            Play(game, "LEG_RLK_125", minion.Id);
            Check(minion.Zone.Type == Zone.GRAVEYARD, "the minion is destroyed");
            Check(game.Player1.Hero.Health == 27, $"Obliterate deals 3 to my own hero: {game.Player1.Hero.Health}");
        });
    }

    // LEG_RLK_082：亡语回手，再打出时付生命不付法力。
    private static void DeathbringerSaurfang()
    {
        Scenario("LEG_RLK_082", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "LEG_RLK_082");
            Play(game, "LEG_RLK_082");
            var saurfang = game.Player1.BoardZone.First(m => m.Card.Id == "LEG_RLK_082");
            Kill(game, saurfang);
            var returned = InHand(game.Player1, "LEG_RLK_082");
            Check(returned != null, "the Deathrattle returns Saurfang to the hand");
            Check(returned.AuraEffects?.CardCostHealth == true, "the returned card costs Health instead of Mana");
            game.Player1.Hero.Damage = 5;
            Play(game, "LEG_RLK_082");
            Check(game.Player1.Hero.Health == 20, $"playing it again pays 5 Health: {game.Player1.Hero.Health}");
            Check(game.Player1.UsedMana == 0, $"no Mana is spent: {game.Player1.UsedMana}");
        });
    }

    // RLK_018：3 点伤害；目标死亡才召唤 2/2 突袭僵尸。
    private static void PlagueStrike()
    {
        Scenario("RLK_018", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_018", "RLK_018");
            var frail = Summon(game.Player2, "CS2_168");
            Play(game, "RLK_018", frail.Id);
            var zombie = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "RLK_018t");
            Check(frail.Zone.Type == Zone.GRAVEYARD && zombie != null, "a dying target summons the Zombie");
            Check(zombie.AttackDamage == 2 && zombie.Health == 2 && zombie.Card[GameTag.RUSH] == 1, "the Zombie is a 2/2 with Rush");

            var tanky = Summon(game.Player2, "CS2_179");
            Play(game, "RLK_018", tanky.Id);
            Check(tanky.Zone.Type == Zone.PLAY && tanky.Health == 2, "a surviving target takes the 3 damage only");
            Check(game.Player1.BoardZone.Count == 1, "no second Zombie is summoned");
        });
    }

    // RLK_035：一份残骸引爆全场 1 点，有随从存活就重复；没残骸不引爆。
    private static void CorpseExplosion()
    {
        Scenario("RLK_035", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_035");
            var mine = Summon(game, "CS2_179");
            var theirs = Summon(game.Player2, "CS2_179");
            CorpseRules.Gain(game.Player1, 2);
            Play(game, "RLK_035");
            Check(mine.Health == 3 && theirs.Health == 3,
                $"two detonations of 1 hit every minion: minions at {mine.Health} and {theirs.Health}");
            Check(CorpseRules.Available(game.Player1) == 0, "two Corpses were spent");

            game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_035");
            mine = Summon(game, "CS2_179");
            theirs = Summon(game.Player2, "CS2_179");
            Play(game, "RLK_035");
            Check(mine.Health == 5 && theirs.Health == 5, "without Corpses nothing detonates");
        });
    }

    // RLK_516：英雄攻击随从后对敌方英雄 2 点；打英雄不触发（另开一局，英雄一回合只攻击一次）。
    private static void BoneBreaker()
    {
        Scenario("RLK_516", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_516");
            Play(game, "RLK_516");
            Check(game.Player1.Hero.Weapon?.Card.Id == "RLK_516", "the weapon is equipped");
            var minion = Summon(game.Player2, "CS2_168");
            Check(game.Process(HeroAttackTask.Any(game.Player1, minion)), "the hero attacks the minion");
            Check(game.Player2.Hero.Health == 28, $"the enemy hero takes 2 after the hero attacks a minion: {game.Player2.Hero.Health}");

            game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_516");
            Play(game, "RLK_516");
            Check(game.Process(HeroAttackTask.Any(game.Player1, game.Player2.Hero)), "the hero attacks the enemy hero");
            Check(game.Player2.Hero.Health == 28, "attacking the hero deals the weapon damage only");
        });
    }

    // RLK_706：余局每个自己回合结束对对手 3 点；自己死了还在。
    private static void AlexandrosMograine()
    {
        Scenario("RLK_706", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_706");
            Play(game, "RLK_706");
            EndTurn(game, game.Player1);
            Check(game.Player2.Hero.Health == 27, $"3 damage at the end of my turn: {game.Player2.Hero.Health}");
            EndTurn(game, game.Player2);
            Check(game.Player1.Hero.Health == 30, "nothing at the end of the opponent's turn");
            EndTurn(game, game.Player1);
            Check(game.Player2.Hero.Health == 24, $"3 damage again on the next turn: {game.Player2.Hero.Health}");
            EndTurn(game, game.Player2);
            Check(game.CurrentPlayer == game.Player1, "it is my turn again");
            Kill(game, game.Player1.BoardZone.First(m => m.Card.Id == "RLK_706"));
            EndTurn(game, game.Player1);
            Check(game.Player2.Hero.Health == 21, $"the effect lasts for the rest of the game: {game.Player2.Hero.Health}");
        });
        // 两张：各挂一个，回合结束一共 6 点。
        Scenario("RLK_706 twice", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_706", "RLK_706");
            Play(game, "RLK_706");
            Play(game, "RLK_706");
            EndTurn(game, game.Player1);
            Check(game.Player2.Hero.Health == 24, $"two Mograines deal 6 at the end of the turn: {game.Player2.Hero.Health}");
        });
        // 英雄身上已经挂着一个触发：时光领主迪奥斯让战吼触发两次，同一个战吼的第二遍挂在英雄身上时，第一遍的触发还在。
        // 2026-12-13 的 39,060 局里有 79 局死在这里（「already has an activated trigger」）。
        Scenario("RLK_706 with its Battlecry doubled", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "TIME_064", "RLK_706");
            Play(game, "TIME_064");
            Check(game.Player1.ExtraBattlecry, "Chrono-Lord Deios doubles Battlecries");
            Play(game, "RLK_706");
            EndTurn(game, game.Player1);
            // 两遍战吼各挂一个效果，迪奥斯让回合结束的效果触发两次：3 点 × 2 × 2。
            Check(game.Player2.Hero.Health == 18, $"both runs of the Battlecry hang their effect and each fires twice under Deios: 12 damage, got {30 - game.Player2.Hero.Health}");
        });
    }

    // RLK_730：感染敌方随从；自己回合结束各吃 2 点，吸血回血；对手回合不触发。
    private static void BloodBoil()
    {
        Scenario("RLK_730", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_730");
            var frail = Summon(game.Player2, "CS2_168");
            var tanky = Summon(game.Player2, "CS2_179");
            game.Player1.Hero.Damage = 4;
            Play(game, "RLK_730");
            Check(frail.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_730e") == true
                    && tanky.AppliedEnchantments?.Any(e => e.Card.Id == "RLK_730e") == true,
                "all enemy minions are infected");
            EndTurn(game, game.Player1);
            Check(frail.Zone.Type == Zone.GRAVEYARD && tanky.Health == 3,
                $"the infection deals 2 at the end of my turn: the tanky minion at {tanky.Health}");
            Check(game.Player1.Hero.Health == 29, $"the tick lifesteals 3 real damage: hero at {game.Player1.Hero.Health}");
            EndTurn(game, game.Player2);
            Check(tanky.Health == 3, "nothing at the end of the opponent's turn");
            EndTurn(game, game.Player1);
            Check(tanky.Health == 1, $"it ticks on every turn of mine: {tanky.Health}");
        });
    }

    // RLK_741：消灭所有其他随从，敌方每只给一份残骸。
    private static void Soulstealer()
    {
        Scenario("RLK_741", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "RLK_741");
            var mine = Summon(game, "CS2_168");
            var enemy1 = Summon(game.Player2, "CS2_168");
            var enemy2 = Summon(game.Player2, "CS2_179");
            Play(game, "RLK_741");
            var stealer = game.Player1.BoardZone.Single();
            Check(stealer.Card.Id == "RLK_741", "Soulstealer survives its own Battlecry");
            Check(mine.Zone.Type == Zone.GRAVEYARD && enemy1.Zone.Type == Zone.GRAVEYARD && enemy2.Zone.Type == Zone.GRAVEYARD,
                "all other minions are destroyed");
            Check(CorpseRules.Available(game.Player1) == 3,
                $"one Corpse from my minion's death plus one per enemy destroyed: {CorpseRules.Available(game.Player1)}");
        });
    }

    // TOY_823：套牌里有鲜血符文牌就获得吸血；没有就不给。
    private static void RainbowSeamstress()
    {
        Scenario("TOY_823", () => {
            // TOY_826 的符文是鲜血（卡表 runeCost blood 1）。
            var deck = new List<Card> { Cards.FromId("TOY_826") };
            deck.AddRange(Copies("CS2_168", 9));
            var game = NewGame(deck, Copies("CS2_168", 10));
            SetHand(game, game.Player1, "TOY_823");
            Play(game, "TOY_823");
            var seamstress = game.Player1.BoardZone.First(m => m.Card.Id == "TOY_823");
            Check(seamstress[GameTag.LIFESTEAL] == 1, "a Blood rune card in the deck grants Lifesteal");
            Check(seamstress[GameTag.REBORN] == 0 && seamstress[GameTag.RUSH] == 0, "no Frost or Unholy runes, no Reborn or Rush");

            game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "TOY_823");
            Play(game, "TOY_823");
            seamstress = game.Player1.BoardZone.First(m => m.Card.Id == "TOY_823");
            Check(seamstress[GameTag.LIFESTEAL] == 0 && seamstress[GameTag.REBORN] == 0 && seamstress[GameTag.RUSH] == 0,
                "a deck without rune cards grants nothing");
        });
    }

    // TTN_850：三种疫病洗进对手牌库；对手抽到疫病时施放并且再洗回一份。
    private static void Helya()
    {
        Scenario("TTN_850", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "TTN_850");
            game.Player1.Hero.Damage = 4;
            Play(game, "TTN_850");
            foreach (string plague in new[] { "TTN_450t", "TTN_450t2", "TTN_450t3" })
                Check(game.Player2.DeckZone.Any(c => c.Card.Id == plague), $"{plague} is shuffled into the enemy deck");
            Check(game.Player2.Hero.AppliedEnchantments?.Any(e => e.Card.Id == "TTN_850e1") == true,
                "the enemy hero carries the unending enchantment");
            int deckCount = game.Player2.DeckZone.Count;
            PutOnTop(game.Player2, "TTN_450t");
            int deckWithExtra = game.Player2.DeckZone.Count;
            Generic.Draw(game.Player2);
            Check(game.Player2.Hero.Health == 28, $"the drawn plague casts on draw and deals 2: enemy hero at {game.Player2.Hero.Health}");
            Check(game.Player1.Hero.Health == 28, "Blood Plague restores 2 to the enemy hero of the drawer");
            Check(game.Player2.DeckZone.Count == deckWithExtra,
                $"the plague is unending: the deck is back to {deckWithExtra}, what it held before the draw ({deckCount} + the one put on top)");
            Check(game.Player2.DeckZone.Any(c => c.Card.Id == "TTN_450t"), "a fresh copy is shuffled back");
        });
    }

    // VAC_514：亡语召唤 1/1 复生恐惧猎犬；再死一次重生出来。
    private static void DreadhoundHandler()
    {
        Scenario("VAC_514", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "VAC_514");
            Play(game, "VAC_514");
            var handler = game.Player1.BoardZone.First(m => m.Card.Id == "VAC_514");
            Kill(game, handler);
            var hound = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "VAC_514t");
            Check(hound != null && hound.AttackDamage == 1 && hound.Health == 1, "the Deathrattle summons a 1/1 Dreadhound");
            Kill(game, hound);
            var reborn = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "VAC_514t");
            Check(reborn != null && reborn[GameTag.HAS_BEEN_REBORN] == 1, "the Dreadhound's Reborn brings it back once");
        });
    }

    // WW_373：每个随从死亡 -1 费；亡语夺取一个敌方随从。
    private static void ReskaThePitBoss()
    {
        Scenario("WW_373", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            var first = Summon(game, "CS2_168");
            Kill(game, first);
            SetHand(game, game.Player1, "WW_373");
            var reska = InHand(game.Player1, "WW_373");
            Check(reska.Cost == 19, $"one minion died this game, the cost is 19: {reska.Cost}");
            var second = Summon(game, "CS2_168");
            Kill(game, second);
            Check(reska.Cost == 18, $"two deaths, the cost is 18: {reska.Cost}");
            var taken = Summon(game.Player2, "CS2_168");
            var onBoard = Summon(game, "WW_373");
            Kill(game, onBoard);
            Check(taken.Controller == game.Player1 && taken.Zone == game.Player1.BoardZone,
                "the Deathrattle takes control of the enemy minion");
            Check(game.Player2.BoardZone.IsEmpty, "the enemy board is empty");
        });
    }

    // YOG_511：发现一张武器进手牌（选项来自随机卡池，不一定是牌库里的那把）；3 份残骸换 +1/+1。
    private static void RunesOfDarkness()
    {
        Scenario("YOG_511", () => {
            var game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "YOG_511");
            CorpseRules.Gain(game.Player1, 3);
            Play(game, "YOG_511");
            var choice = game.Player1.Choice;
            Check(choice != null, "the Discover is pending");
            int weaponChoice = choice.Choices.First(id => game.IdEntityDic[id].Card.Type == CardType.WEAPON);
            Check(game.Process(ChooseTask.Pick(game.Player1, weaponChoice)), "picking the weapon is accepted");
            var weapon = (Weapon)game.Player1.HandZone.Single(p => p.Card.Type == CardType.WEAPON);
            Check(weapon != null, "the discovered weapon is in the hand");
            var buff = weapon.AppliedEnchantments?.FirstOrDefault(e => e.Card.Id == "YOG_511e");
            Check(buff != null, "3 Corpses are spent and the weapon is buffed");
            Check(weapon.AttackDamage == weapon.Card.ATK + 1 && weapon.Durability == weapon.Card.Health + 1,
                $"the weapon is +1/+1: {weapon.AttackDamage}/{weapon.Durability} over {weapon.Card.ATK}/{weapon.Card.Health}");
            Check(CorpseRules.Available(game.Player1) == 0, "three Corpses were spent");

            game = NewGame(Copies("CS2_168", 10), Copies("CS2_168", 10));
            SetHand(game, game.Player1, "YOG_511");
            Play(game, "YOG_511");
            choice = game.Player1.Choice;
            weaponChoice = choice.Choices.First(id => game.IdEntityDic[id].Card.Type == CardType.WEAPON);
            Check(game.Process(ChooseTask.Pick(game.Player1, weaponChoice)), "picking the weapon is accepted");
            weapon = (Weapon)game.Player1.HandZone.Single(p => p.Card.Type == CardType.WEAPON);
            Check(weapon.AttackDamage == weapon.Card.ATK && weapon.Durability == weapon.Card.Health,
                "without Corpses the weapon is not buffed");
        });
    }

    // HERO_11bp：死骑英雄技能召唤 1/1 冲锋食尸鬼，回合结束死亡。
    private static void GhoulCharge()
    {
        Scenario("HERO_11bp", () => {
            var game = new Game(new GameConfig {
                RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
                FormatType = FormatType.FT_WILD, WildLeague = true, EnableCorpses = true,
                Player1HeroCard = Cards.FromId("HERO_11"), Player1HeroClass = CardClass.DEATHKNIGHT,
                Player1Deck = Copies("CS2_168", 30).ToList(), Player2Deck = Copies("CS2_168", 30).ToList() });
            game.StartGame();
            game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
            Check(game.Process(HeroPowerTask.Any(game.Player1)), "the Ghoul Charge hero power is accepted");
            var ghoul = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "HERO_11bpt");
            Check(ghoul != null && ghoul.AttackDamage == 1 && ghoul[GameTag.CHARGE] == 1,
                "the hero power summons a 1/1 Ghoul with Charge");
            EndTurn(game, game.Player1);
            Check(ghoul.Zone.Type == Zone.GRAVEYARD, "the Ghoul dies at the end of the turn");
        });
    }

    // ---------------------------------------------------------------- 冒烟局

    // 两副牌表：这一批能打出的 21 张卡加填充牌凑满 30 张，死骑英雄（HERO_11，dbf 78065）。
    private static DeckList SmokeDeck(string id, params string[] cards)
    {
        var deck = new Deck { HeroDbfId = DeathKnightHero, Format = FormatType.FT_WILD };
        foreach (string cardId in cards)
            deck.CardDbfIds[Cards.FromId(cardId).AssetId] = deck.CardDbfIds.TryGetValue(Cards.FromId(cardId).AssetId, out int count) ? count + 1 : 1;
        return DeckList.FromCode(DeckSerializer.Serialize(deck, false), id, id);
    }

    private static void Smoke()
    {
        var first = new List<string>();
        foreach (string id in new[] { "JAM_006", "DEEP_017", "TOY_826", "LEG_RLK_715", "RLK_051", "NX2_036", "VAC_437",
                     "LEG_RLK_125", "RLK_018", "RLK_516" })
            first.AddRange(new[] { id, id });
        first.AddRange(new[] { "LEG_RLK_071", "RLK_035", "RLK_706", "CS2_179", "CS2_179", "CS2_168", "CS2_168", "CS2_168", "CS2_121", "CS2_121" });
        var second = new List<string>();
        foreach (string id in new[] { "LEG_RLK_082", "RLK_741", "TOY_823", "TTN_850", "VAC_514", "RLK_730", "YOG_511" })
            second.AddRange(new[] { id, id });
        second.AddRange(new[] { "WW_373", "CS2_179", "CS2_179", "CS2_179", "CS2_179", "CS2_168", "CS2_168", "CS2_168",
            "CS2_168", "CS2_168", "CS2_024", "CS2_024", "CS2_029", "CS2_029", "CS2_029", "CS2_029" });
        var deck1 = SmokeDeck("deathknight-smoke-1", first.ToArray());
        var deck2 = SmokeDeck("deathknight-smoke-2", second.ToArray());
        Check(deck1.Cards.Count == 30 && deck2.Cards.Count == 30 && deck1.Hero.Id == "HERO_11" && deck2.Hero.Id == "HERO_11",
            $"the two smoke decks hold 30 cards each under the Death Knight hero: {deck1.Cards.Count}/{deck2.Cards.Count}");
        Check(deck1.Cards.Concat(deck2.Cards).All(card => card.Implemented && (Behaved.Contains(card.Id) || Fillers.Contains(card.Id))),
            "every card of the smoke decks has a behaviour and is either from this batch or a filler");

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
        var never = Behaved.Where(id => !played.ContainsKey(id)).ToList();
        Check(never.Count == 0, $"never played in {games} smoke games: {string.Join(", ", never)}");
        Console.WriteLine($"  {games} smoke games, every card of the batch played; the least played one was played {Behaved.Where(id => played.ContainsKey(id)).Min(id => played[id])} times");
    }
}
