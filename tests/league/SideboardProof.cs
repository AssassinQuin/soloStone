using System;
using System.Collections.Generic;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 副牌组（Actions/DeckbuildingRules）的规则：乐队经理精英牛头人酋长的乐队、奇利亚斯豪华版3000型的模块；一条一个场景，
// 规则出处写在 DeckbuildingRules 的说明里；倒数第二段按环境统计文件逐副校验并报告乐队里引擎还没有行为的牌，最后一段是冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SideboardProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    internal const string Manager = "ETC_080", Zilliax = "TOY_330";
    internal const string Recursive = "TOY_330t92", Haywire = "TOY_330t93", Power = "TOY_330t94", Pylon = "TOY_330t95",
        Virus = "TOY_330t96", Twin = "TOY_330t97", Ticking = "TOY_330t98", Perfect = "TOY_330t99";
    private const string Fireball = "CS2_029", Brann = "LOE_077", Silence = "EX1_332";
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    [GroupProof("sideboard")]
    internal static void Run()
    {
        BandIsValidated();
        BandIsTakenOneByOne();
        BandBelongsToThePlayer();
        BandWithDuplicates();
        BandToAFullHand();
        ZilliaxIsValidated();
        ZilliaxIsTheSumOfItsModules();
        ZilliaxPlaysAsComposed();
        ZilliaxIsNeverGenerated();
        MetaFileSideboards();
        Smoke();
    }

    internal static Dictionary<string, string[]> Band(params string[] picks) =>
        new Dictionary<string, string[]> { [Manager] = picks };

    internal static Dictionary<string, string[]> Modules(string first, string second, string art = "TOY_330t5") =>
        new Dictionary<string, string[]> { [Zilliax] = art == null ? new[] { first, second } : new[] { first, second, art } };

    private static string[] DeckWith(string card, params string[] alsoInDeck) =>
        new[] { card }.Concat(alsoInDeck).Concat(Enumerable.Repeat(MechanicProof.Wisp, 29 - alsoInDeck.Length)).ToArray();

    private static string Refused(string[] main, IReadOnlyDictionary<string, string[]> sideboards, CardClass heroClass)
    {
        try { DeckbuildingRules.Validate(main, sideboards, FormatType.FT_WILD, heroClass: heroClass); return null; }
        catch (InvalidOperationException e) { return e.Message; }
    }

    // 开一局到一号玩家的行动阶段，牌表不洗：一号玩家的起手牌就是牌表的前四张。
    internal static Game NewGame(IEnumerable<Card> deck1, IEnumerable<Card> deck2,
        IReadOnlyDictionary<string, string[]> sideboards1 = null, IReadOnlyDictionary<string, string[]> sideboards2 = null)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true,
            Player1Deck = deck1.ToList(), Player2Deck = deck2.ToList(),
            Player1Sideboards = sideboards1, Player2Sideboards = sideboards2 });
        game.StartGame();
        return game;
    }

    // 一号玩家的牌表顶是合成后的齐利亚斯，后面是小精灵：它在起手牌里。
    internal static Game ZilliaxGame(string first, string second) => NewGame(
        new List<Card> { Cards.FromId(Zilliax) }.Concat(Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 29)),
        Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30), Modules(first, second));

    internal static string[] BandLeft(Controller player) =>
        DeckbuildingRules.Remaining(player, Manager).Select(p => p.Card.Id).ToArray();

    private static IPlayable DrawnZilliax(Controller player) => player.HandZone.Single(c => c.Card.Id == Zilliax);

    // 乐队正好三张，遵守普通构筑规则：和主牌组合计不超张数上限，本职业或中立，不是英雄牌，奇利亚斯在黑名单里，
    // 雷纳索尔王子也不行（带副牌组的卡和雷纳索尔这些改变构筑的卡都不进乐队，DeckbuildingRules.ChangesDeckBuilding）。
    private static void BandIsValidated()
    {
        var deck = DeckWith(Manager);
        Check(Refused(deck, null, CardClass.INVALID)?.Contains("Missing sideboard selections for ETC_080") == true,
            "a deck with the band manager and no band is refused");
        Check(Refused(deck, Band(MechanicProof.Raptor, MechanicProof.Ogre), CardClass.INVALID)?.Contains("Missing sideboard") == true,
            "a band of two is refused");
        foreach (var bad in new[] {
            Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar, MechanicProof.Taunt),
            Band(Zilliax, MechanicProof.Raptor, MechanicProof.Ogre), Band("HERO_08", MechanicProof.Raptor, MechanicProof.Ogre),
            Band(MechanicProof.Raptor, MechanicProof.Ogre, "REV_018") })
            Check(Refused(deck, bad, CardClass.INVALID)?.Contains("Invalid deckbuilding sideboard") == true,
                "a band of four, one with Zilliax, one with a hero card or one with Prince Renathal is refused: ["
                + string.Join(", ", bad[Manager]) + "]");
        // 乐队经理自己的那张被「改变构筑的卡」谓词挡住（DeckbuildingRules.ChangesDeckBuilding）；
        // 传说的合并张数上限照旧，用乐队里放主牌已有的传说（铜须）钉。
        Check(Refused(deck, Band(Manager, MechanicProof.Raptor, MechanicProof.Ogre), CardClass.INVALID)?.Contains("Invalid deckbuilding sideboard") == true,
            "the band manager cannot be in his own band: the game keeps out the cards that change deck building");
        Check(Refused(DeckWith(Manager, Brann), Band(Brann, MechanicProof.Raptor, MechanicProof.Ogre),
            CardClass.INVALID)?.Contains("copy limit") == true,
            "a legend the deck already holds cannot enter the band either: the copy limits combine");
        Check(Refused(DeckWith(Manager, MechanicProof.Raptor), Band(MechanicProof.Raptor, MechanicProof.Raptor, MechanicProof.Ogre),
            CardClass.INVALID)?.Contains("copy limit") == true, "two copies in the band and one in the deck are three: refused");
        Check(Refused(deck, Band(MechanicProof.Raptor, MechanicProof.Raptor, MechanicProof.Ogre), CardClass.INVALID) == null,
            "two copies of a card the deck does not hold are a legal band");
        Check(Refused(deck, Band(Fireball, MechanicProof.Raptor, MechanicProof.Ogre), CardClass.HUNTER)?.Contains("Invalid") == true,
            "a Hunter deck's band holds no Mage spell");
        Check(Refused(deck, Band(Fireball, MechanicProof.Raptor, MechanicProof.Ogre), CardClass.MAGE) == null, "a Mage deck's band may hold Fireball");
        Check(Refused(deck, Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar), CardClass.HUNTER) == null,
            "a band of neutrals suits every class");
        Check(Refused(Enumerable.Repeat(MechanicProof.Wisp, 30).ToArray(), Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar),
            CardClass.INVALID)?.Contains("Invalid") == true, "a band without the band manager in the deck is refused");
        Check(Refused(deck, new Dictionary<string, string[]> { [MechanicProof.Raptor] = new[] { MechanicProof.Ogre } },
            CardClass.INVALID)?.Contains("Invalid") == true, "a sideboard of a card that has none is refused");
    }

    // 战吼三选一，选中的进手牌并离开乐队；再战吼是二选一，然后是那一张；乐队空了以后没有选项。
    private static void BandIsTakenOneByOne()
    {
        var game = NewGame(MechanicProof.Deck(Manager), MechanicProof.Deck(), Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar));
        var player = game.Player1;
        Check(player.DeckCards.Count == 30 && player.DeckCards.All(c => c.Id != MechanicProof.Raptor && c.Id != MechanicProof.Ogre),
            "the band is not part of the deck");
        string[] picks = { MechanicProof.Raptor, MechanicProof.Boar, MechanicProof.Ogre };
        string[][] left = { new[] { MechanicProof.Ogre, MechanicProof.Boar }, new[] { MechanicProof.Ogre }, Array.Empty<string>() };
        int[] offered = { 3, 2, 1, 0 };
        for (int time = 0; time < 4; time++)
        {
            MechanicProof.SetHand(player, Manager);
            MechanicProof.Mana(player, 10);
            MechanicProof.Play(player, MechanicProof.InHand(player, Manager));
            Check(MechanicProof.PendingOptions(game, player) == offered[time],
                $"Battlecry {time + 1}: the band has {3 - time} cards left and the Discover offers {offered[time]}");
            if (time == 3)
            {
                Check(MechanicProof.Hand(player).Length == 0, "with an empty band the Battlecry adds nothing to the hand");
                break;
            }
            MechanicProof.Answer(game, player, p => p.Card.Id == picks[time]);
            Check(MechanicProof.Hand(player).SequenceEqual(new[] { picks[time] }),
                $"the pick goes to the hand: [{string.Join(", ", MechanicProof.Hand(player))}]");
            Check(BandLeft(player).SequenceEqual(left[time]), $"the pick leaves the band: [{string.Join(", ", BandLeft(player))}]");
        }
        Check(player.BoardZone.Count == 4 && player.BoardZone.All(m => m.AttackDamage == 4 && m.Health == 4),
            "each play put a 4/4 band manager on the board");
    }

    // 乐队属于玩家：偷来、复制来的乐队经理从自己的乐队里发现；没有乐队就发现不了。
    private static void BandBelongsToThePlayer()
    {
        var game = NewGame(MechanicProof.Deck(Manager), MechanicProof.Deck(Manager),
            Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar), Band(MechanicProof.Taunt, MechanicProof.Golem, MechanicProof.Boar));
        var player = game.Player1;
        var other = game.Player2;
        MechanicProof.SetHand(player, Manager);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Manager));
        Check(MechanicProof.PendingOptions(game, player) == 3, "the first player's band manager offers the first player's band");
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Raptor);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(other, Manager);
        MechanicProof.Mana(other, 10);
        MechanicProof.Play(other, MechanicProof.InHand(other, Manager));
        Check(MechanicProof.PendingOptions(game, other) == 3
            && MechanicProof.PendingOptions(game, other) == DeckbuildingRules.Remaining(other, Manager).Length,
            "the opponent's band manager offers the opponent's band");
        Check(BandLeft(other).Length == 3 && BandLeft(player).Length == 2, "the two bands are separate");
        MechanicProof.Answer(game, other, p => p.Card.Id == MechanicProof.Taunt);
        Check(MechanicProof.Hand(other).SequenceEqual(new[] { MechanicProof.Taunt })
            && BandLeft(other).SequenceEqual(new[] { MechanicProof.Golem, MechanicProof.Boar }),
            "the opponent took the Taunt out of the opponent's band");

        game = NewGame(MechanicProof.Deck(Manager), MechanicProof.Deck(), Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar));
        player = game.Player1;
        other = game.Player2;
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(other, Manager);
        MechanicProof.Mana(other, 10);
        MechanicProof.Play(other, MechanicProof.InHand(other, Manager));
        Check(MechanicProof.PendingOptions(game, other) == 0 && MechanicProof.Hand(other).Length == 0 && BandLeft(player).Length == 3,
            "a band manager played by a player with no band discovers nothing, and the other player's band is not theirs");
    }

    // 乐队里同一张牌有两张：发现里只列一次（照上游 JAIL_831 的写法；Wiki 没写，这是读法）。拿走一张，另一张还在。
    private static void BandWithDuplicates()
    {
        var game = NewGame(MechanicProof.Deck(Manager), MechanicProof.Deck(),
            Band(MechanicProof.Raptor, MechanicProof.Raptor, MechanicProof.Boar));
        var player = game.Player1;
        for (int time = 0; time < 3; time++)
        {
            MechanicProof.SetHand(player, Manager);
            MechanicProof.Mana(player, 10);
            MechanicProof.Play(player, MechanicProof.InHand(player, Manager));
            Check(MechanicProof.PendingOptions(game, player) == (time == 2 ? 1 : 2), $"Discover {time + 1}: {3 - Math.Min(time, 2)} cards in the band, two of them alike");
            MechanicProof.Answer(game, player, p => p.Card.Id == (time == 2 ? MechanicProof.Boar : MechanicProof.Raptor));
        }
        Check(BandLeft(player).Length == 0, "each pick took one copy: [Raptor, Raptor, Boar] took Raptor twice, then Boar");
    }

    // 布莱恩·铜须（LOE_077）让战吼发现两次。手牌只剩一个空位：第一张进手牌，第二张发现时手牌已满，那张被烧掉，但同样离开乐队。
    private static void BandToAFullHand()
    {
        var game = NewGame(MechanicProof.Deck(Manager), MechanicProof.Deck(), Band(MechanicProof.Raptor, MechanicProof.Ogre, MechanicProof.Boar));
        var player = game.Player1;
        // 布莱恩·铜须是 LOE_077（EX1_295 是寒冰屏障：凭记忆写卡牌编号错过一次，这里按名字核对）。
        Check(Cards.FromId(Brann).Name == "Brann Bronzebeard" && Cards.FromId(Brann).Type == CardType.MINION, "LOE_077 is Brann Bronzebeard");
        LeagueCardsProof.Summon(player, Brann);
        MechanicProof.SetHand(player, new[] { Manager }.Concat(Enumerable.Repeat(MechanicProof.Coin, 9)).ToArray());
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Manager));
        Check(MechanicProof.PendingOptions(game, player) == 3, "with Brann the Battlecry still offers the three cards first");
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Raptor);
        Check(MechanicProof.PendingOptions(game, player) == 2, "with Brann the Battlecry discovers a second time");
        MechanicProof.Answer(game, player, p => p.Card.Id == MechanicProof.Ogre);
        Check(player.HandZone.Count == 10 && player.HandZone.Any(c => c.Card.Id == MechanicProof.Raptor)
            && player.GraveyardZone.Any(c => c.Card.Id == MechanicProof.Ogre) && BandLeft(player).SequenceEqual(new[] { MechanicProof.Boar }),
            $"the hand was full at the second pick: that card is burnt and still leaves the band; hand {player.HandZone.Count}, band [{string.Join(", ", BandLeft(player))}]");
    }

    // 必须正好两个不同的模块；外观件可以有一个，也可以没有（它不影响对局）。
    private static void ZilliaxIsValidated()
    {
        var deck = DeckWith(Zilliax);
        Check(Refused(deck, null, CardClass.INVALID)?.Contains("Missing sideboard selections for TOY_330") == true,
            "a deck with Zilliax and no modules is refused");
        Check(Refused(deck, Modules(Perfect, Perfect), CardClass.INVALID)?.Contains("Invalid") == true, "the same module twice is refused");
        foreach (var slots in new[] { new[] { Perfect }, new[] { Perfect, Twin, Ticking }, new[] { Perfect, MechanicProof.Raptor },
            new[] { Perfect, Twin, "TOY_330t5", "TOY_330t6" } })
            Check(Refused(deck, new Dictionary<string, string[]> { [Zilliax] = slots }, CardClass.INVALID)?.Contains("Invalid") == true,
                "one module, three modules, a card that is no module or two art pieces are refused: [" + string.Join(", ", slots) + "]");
        Check(Refused(deck, Modules(Perfect, Twin), CardClass.INVALID) == null, "two modules and an art piece are accepted");
        Check(Refused(deck, Modules(Perfect, Twin, null), CardClass.INVALID) == null, "two modules without an art piece are accepted");
        Check(Refused(deck, Modules(Perfect, Twin, "TOY_330t6"), CardClass.INVALID) == null,
            "an art piece the engine holds no card for is accepted: it changes no rule");
        Check(Refused(Enumerable.Repeat(MechanicProof.Wisp, 30).ToArray(), Modules(Perfect, Twin), CardClass.INVALID)?.Contains("Invalid") == true,
            "modules without Zilliax in the deck are refused");
    }

    // 八个模块两两组合，两种次序都算：费用、攻击力、生命值是两个模块的和，关键词取并集，两张牌的文本都在，
    // 亡语、触发、光环、战吼按模块拼起来，模块编号记在标签 471、472 上。
    private static void ZilliaxIsTheSumOfItsModules()
    {
        var modules = DeckbuildingRules.ZilliaxModules;
        Check(modules.Length == 8 && DeckbuildingRules.SlotCount(Zilliax) == 3 && DeckbuildingRules.HasSideboard(Zilliax),
            "Zilliax is a deck-building card with eight modules");
        int pairs = 0;
        for (int i = 0; i < modules.Length; i++)
            for (int j = 0; j < modules.Length; j++)
            {
                if (i == j) continue;
                var a = Cards.FromId(modules[i]);
                var b = Cards.FromId(modules[j]);
                var z = DeckbuildingRules.StartingCard(Cards.FromId(Zilliax), Modules(modules[i], modules[j]));
                string pair = modules[i] + "+" + modules[j];
                Check(z != null && z.Id == Zilliax && z.Name == "Zilliax Deluxe 3000" && z.Collectible && z.IsRace(Race.MECHANICAL)
                    && z.Cost == a.Cost + b.Cost && z.ATK == a.ATK + b.ATK && z.Health == a.Health + b.Health,
                    $"{pair}: {a.Cost + b.Cost} mana {a.ATK + b.ATK}/{a.Health + b.Health}, named Zilliax Deluxe 3000, a collectible Mech");
                Check(z[GameTag.MODULAR_ENTITY_PART_1] == a.AssetId && z[GameTag.MODULAR_ENTITY_PART_2] == b.AssetId
                    && z.Text.Contains(a.Text) && z.Text.Contains(b.Text), $"{pair}: both modules are recorded and both texts are on the card");
                foreach (var tag in new[] { GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.LIFESTEAL, GameTag.RUSH, GameTag.POISONOUS,
                    GameTag.BATTLECRY, GameTag.DEATHRATTLE, (GameTag)1211 })
                    if (a[tag] != 0 || b[tag] != 0)
                        Check(z[tag] == Math.Max(a[tag], b[tag]), $"{pair}: keyword tag {(int)tag} is taken from the modules: {z[tag]}");
                Check((z.Power.DeathrattleTask != null) == (a.Power?.DeathrattleTask != null || b.Power?.DeathrattleTask != null)
                    && (z.Power.Trigger != null) == (a.Power?.Trigger != null || b.Power?.Trigger != null)
                    && (z.Power.Aura != null) == (a.Power?.Aura != null || b.Power?.Aura != null)
                    && (z.Power.PowerTask != null) == (a.Power?.PowerTask != null || b.Power?.PowerTask != null),
                    $"{pair}: Deathrattle, trigger, aura and Battlecry come from the modules");
                pairs++;
            }
        Check(pairs == 56, "eight modules give 28 pairs, 56 in both orders");
        Console.WriteLine($"  Zilliax: {pairs} module pairs are the sum of their modules");
    }

    // 环境统计里的四种组合各打一张；再各看一个模块的效果。
    private static void ZilliaxPlaysAsComposed()
    {
        PlaysComposed(Perfect, Twin);
        PlaysComposed(Perfect, Haywire);
        PlaysComposed(Ticking, Pylon);
        PlaysComposed(Haywire, Power);
        TwinSummonsItsTwin();
        TickingAndPylon();
        HaywireAndPower();
        RecursiveAndVirus();
    }

    private static void PlaysComposed(string first, string second)
    {
        var game = ZilliaxGame(first, second);
        var player = game.Player1;
        var a = Cards.FromId(first);
        var b = Cards.FromId(second);
        var z = DrawnZilliax(player);
        int cost = a.Cost + b.Cost, attack = a.ATK + b.ATK, health = a.Health + b.Health;
        Check(z.Cost == cost && z[GameTag.ATK] == attack && z[GameTag.HEALTH] == health,
            $"{first}+{second}: drawn from the deck it is a {cost} mana {attack}/{health}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, z);
        var body = (Minion)z;
        Check(body.Zone == player.BoardZone && body.AttackDamage == attack && body.Health == health,
            $"{first}+{second}: in play with the same numbers: {body.AttackDamage}/{body.Health}");
        foreach (var tag in new[] { GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.LIFESTEAL, GameTag.RUSH, GameTag.POISONOUS })
            Check(body[tag] == Math.Max(a[tag], b[tag]), $"{first}+{second}: keyword tag {(int)tag} in play comes from the modules: {body[tag]}");
    }

    private static void TwinSummonsItsTwin()
    {
        var game = ZilliaxGame(Perfect, Twin);
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, DrawnZilliax(player));
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id == Zilliax && m.AttackDamage == 6 && m.Health == 5
            && m.HasTaunt && m.HasDivineShield && m.HasLifeSteal && m.IsRush && m.Card[GameTag.MODULAR_ENTITY_PART_1] != 0),
            "Twin: the Battlecry summons a copy of the assembled Zilliax: "
            + string.Join("; ", player.BoardZone.Select(m => $"{m.AttackDamage}/{m.Health} taunt {m.HasTaunt} shield {m.HasDivineShield} lifesteal {m.HasLifeSteal} rush {m.IsRush}")));
    }

    private static void TickingAndPylon()
    {
        var game = ZilliaxGame(Ticking, Pylon);
        var player = game.Player1;
        var z = DrawnZilliax(player);
        Check(z.Cost == 7, "7 mana with no minion beside it");
        var wisps = new[] { LeagueCardsProof.Summon(player, MechanicProof.Wisp), LeagueCardsProof.Summon(player, MechanicProof.Wisp),
            LeagueCardsProof.Summon(player, MechanicProof.Wisp) };
        Check(z.Cost == 4, "Ticking: three friendly minions make it cost 4");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, z);
        var body = (Minion)z;
        Check(body.AttackDamage == 3 && wisps.All(w => w.AttackDamage == 2),
            $"Pylon: the other minions have +1 Attack and Zilliax itself does not: Zilliax {body.AttackDamage}, Wisps {string.Join("/", wisps.Select(w => w.AttackDamage))}");
        MechanicProof.Damage(game, body, 10);
        Check(wisps.All(w => w.AttackDamage == 1), "the +1 Attack leaves with Zilliax");
    }

    private static void HaywireAndPower()
    {
        var game = ZilliaxGame(Haywire, Power);
        var player = game.Player1;
        var z = DrawnZilliax(player);
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, z);
        var body = (Minion)z;
        Check(body.AttackDamage == 5 && body.Health == 7, "in play at 5/7");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Health == 27 && game.Player2.Hero.Health == 30,
            $"Haywire: at the end of its owner's turn the owner's hero takes 3: {player.Hero.Health}/{game.Player2.Hero.Health}");
        MechanicProof.EndTurn(game.Player2);
        Check(body.AttackDamage == 10 && body.Zone == player.BoardZone, $"Power: at the start of its owner's turn its Attack doubles: {body.AttackDamage}");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Health == 24, "Haywire fires again at the next end of turn");
        // 沉默把两个模块一起去掉：翻倍回到 5，回合开始不再翻倍，回合结束不再掉血。
        var other = game.Player2;
        Check(Cards.FromId(Silence).Name == "Silence", "EX1_332 is Silence");
        MechanicProof.SetHand(other, Silence);
        MechanicProof.Mana(other, 10);
        MechanicProof.Play(other, MechanicProof.InHand(other, Silence), body);
        Check(body.AttackDamage == 5 && body.IsSilenced, $"Silence takes the doubled Attack back: {body.AttackDamage}");
        MechanicProof.EndTurn(other);
        MechanicProof.EndTurn(player);
        Check(body.AttackDamage == 5 && player.Hero.Health == 24, "after Silence neither module fires");
    }

    private static void RecursiveAndVirus()
    {
        var game = ZilliaxGame(Recursive, Virus);
        var player = game.Player1;
        var other = game.Player2;
        var z = DrawnZilliax(player);
        var wisp = LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, z);
        var body = (Minion)z;
        Check(body.AttackDamage == 3 && body.Health == 6 && body.Poisonous && body.HasDeathrattle && body.Card.CantBeTargetedBySpells,
            $"Virus and Recursive: 3/6, Poisonous, a Deathrattle, Elusive: poisonous {body.Poisonous} deathrattle {body.HasDeathrattle} elusive {body.Card.CantBeTargetedBySpells}");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(other, Fireball);
        MechanicProof.Mana(other, 10);
        var targets = MechanicProof.Finds(other, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(other, Fireball)).Select(t => t.Target?.Id).ToArray();
        Check(targets.Contains(wisp.Id) && !targets.Contains(body.Id),
            $"Virus: the opponent's Fireball can target the Wisp beside Zilliax but not Zilliax: targets [{string.Join(", ", targets)}]");
        MechanicProof.EndTurn(other);
        int deck = player.DeckZone.Count;
        MechanicProof.Damage(game, body, 10);
        var back = player.DeckZone.SingleOrDefault(p => p.Card.Id == Zilliax);
        Check(body.Zone == player.GraveyardZone && player.DeckZone.Count == deck + 1 && back != null
            && back.Cost == 5 && back[GameTag.ATK] == 3 && back[GameTag.HEALTH] == 6 && back.Card.Power.DeathrattleTask != null,
            "Recursive: its Deathrattle shuffles a copy of the assembled Zilliax into the deck");
    }

    // 齐利亚斯不进随机和发现池（Hearthstone Wiki：在生成禁用名单里）；乐队经理是普通的牌。
    private static void ZilliaxIsNeverGenerated()
    {
        var pool = OfflinePoolManifest.League.Standard.Concat(OfflinePoolManifest.League.Past).Select(m => m.CardId).ToArray();
        Check(!pool.Contains(Zilliax) && !LeaguePools.Extras(OfflinePoolPolicy.Load().BuildManifest()).Any(c => c.Id == Zilliax)
            && Cards.FromId(Zilliax).ExcludeFromLegacyRandomPools, "Zilliax is in no random or discover pool");
        Check(pool.Contains(Manager), "the band manager is an ordinary card of the pool");
    }

    // 环境统计文件里记了副牌组的每一副牌表都要过构筑规则，乐队经理的乐队、齐利亚斯的模块都算；再数一下乐队里引擎还没有行为的牌。
    private static void MetaFileSideboards()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile)).Where(d => d.Sideboards.Count > 0).ToList();
        var failed = new List<string>();
        var noBehaviour = new Dictionary<string, int>();
        var combos = new Dictionary<string, int>();
        int bands = 0, zilliax = 0, picks = 0, passed = 0, bandsWithout = 0;
        foreach (var deck in decks)
        {
            string name = deck.Id ?? deck.Name;
            if (deck.Sideboards.TryGetValue(Manager, out var band))
            {
                bands++;
                bool whole = true;
                foreach (string pick in band)
                {
                    picks++;
                    if (!Cards.FromId(pick).Implemented) { noBehaviour[pick] = noBehaviour.GetValueOrDefault(pick) + 1; whole = false; }
                }
                if (!whole) bandsWithout++;
            }
            if (deck.Sideboards.TryGetValue(Zilliax, out var slots))
            {
                zilliax++;
                string combo = string.Join("+", slots.Where(DeckbuildingRules.IsZilliaxModule));
                combos[combo] = combos.GetValueOrDefault(combo) + 1;
            }
            try
            {
                DeckbuildingRules.Validate(deck.Cards.Select(c => c.Id), deck.Sideboards, FormatType.FT_WILD, heroClass: deck.Hero.Class);
                passed++;
            }
            catch (InvalidOperationException e) { failed.Add(name + ": " + e.Message); }
        }
        Check(bands > 0 && zilliax > 0, $"the meta file records bands ({bands}) and Zilliax decks ({zilliax})");
        Check(failed.Count == 0, $"every sideboard the meta file records passes the deck-building rules: {string.Join("; ", failed.Take(6))}");
        Console.WriteLine($"  meta file: {decks.Count} deck lists with a sideboard, {bands} bands with {picks} picks, {zilliax} Zilliax; {passed} pass the deck-building rules");
        Console.WriteLine($"  Zilliax modules in the meta file: {string.Join(", ", combos.OrderByDescending(c => c.Value).Select(c => c.Key + " " + c.Value))}");
        Console.WriteLine($"  band picks the engine has no behaviour for: {noBehaviour.Count} cards in {bandsWithout} of {bands} bands: "
            + string.Join(", ", noBehaviour.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value)));
    }

    // 冒烟：环境统计里带乐队经理、带齐利亚斯的牌表各取两副（三十张和乐队都有行为的），贪心策略打对镜子，局局要打完。
    private static void Smoke()
    {
        var decks = DeckList.AllFromMetaFile(DeckList.FindFile(MetaFile)).ToList();
        bool Whole(DeckList d) => d.Cards.All(c => c.Implemented)
            && (d.Sideboards.GetValueOrDefault(Manager) ?? Array.Empty<string>()).All(id => Cards.FromId(id).Implemented);
        // 齐利亚斯按合成后的费用从便宜到贵取三副（贵的那张在手牌里坐很久，四局里可能一次都没打出）。
        var zilliaxDecks = decks.Where(d => d.Sideboards.ContainsKey(Zilliax) && Whole(d))
            .OrderBy(d => d.Sideboards[Zilliax].Where(DeckbuildingRules.IsZilliaxModule).Sum(id => Cards.FromId(id).Cost)).Take(3);
        var chosen = decks.Where(d => d.Sideboards.ContainsKey(Manager) && Whole(d)).Take(2).Concat(zilliaxDecks).ToList();
        Check(chosen.Count >= 2, $"the meta file has deck lists with a band manager or with Zilliax whose cards all have a behaviour: {chosen.Count}");
        int managerPlays = 0, zilliaxPlays = 0;
        for (int i = 0; i < chosen.Count; i++)
        {
            var run = MechanicProof.SmokeList("sideboard-" + (chosen[i].Sideboards.ContainsKey(Manager) ? "band" : "zilliax") + "-" + i,
                chosen[i], seeds: 6);
            managerPlays += run.Played.GetValueOrDefault(Manager);
            zilliaxPlays += run.Played.GetValueOrDefault(Zilliax);
        }
        Check(managerPlays > 0, "the band manager was played in the mirror games");
        Check(zilliaxPlays > 0, "Zilliax was played in the mirror games");
        Console.WriteLine($"  sideboard smoke: {managerPlays} band manager plays, {zilliaxPlays} Zilliax plays");
    }
}
