using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 铁锈特使拉斯维克斯（YOP_004，引擎文件 Sets/League/YOP_004.cs）：5 费 5/4 的术士传说恶魔随从，
// 「亡语：随机将三张终极传说随从牌洗入你的牌库。」九张 Prime 的行为也在这个文件里，断言跟着在这组：
// 卡表数值、亡语洗三张 Prime、莫古尔戈 Prime 战吼四只带圣盾的鱼人、瓦什奇 Prime 抽三张法术减三费、
// 卡加斯 Prime 杀死随从拿 10 护甲、姆希凡 Prime 两个选项、圣物守卫 Prime 对手回合无法被选中、
// 西索 Prime 战吼三个复制、卡内雷萨德 Prime 只召唤死过的恶魔、阿卡玛 Prime 打完攻击还在潜行、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class YOP_004Proof
{
    private const string Id = "YOP_004";
    private static readonly string[] Primes = { "BT_019t", "BT_028t", "BT_109t", "BT_123t", "BT_136t", "BT_197t", "BT_210t", "BT_309t", "BT_713t" };

    private static readonly string[] Fillers = { MechanicProof.Ogre, MechanicProof.Wisp, MechanicProof.Boar, MechanicProof.Raptor, MechanicProof.Taunt, MechanicProof.Golem };

    [GroupProof("card-YOP_004")]
    internal static void Run()
    {
        MechanicProof.Registered(new[] { Id }.Concat(Primes).Concat(new[] { "BT_136ta", "BT_136tb", "BT_136tt", "BT_136tt2" }).ToArray());
        Numbers();
        ShufflesThreePrimes();
        MurgurgleSummonsFourMurlocs();
        VashjDrawsDiscountedSpells();
        KargathGainsArmorOnKill();
        MsshiPrimeChooseOne();
        ReliquaryElusiveOnOpponentTurn();
        ZixorSummonsThreeCopies();
        KanrethadOnlyDeadDemons();
        AkamaStaysStealthed();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.WARLOCK && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.DEMON),
            $"Envoy Rustwix is a 5 mana 5/4 Warlock legendary Demon with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var msshi = Cards.FromId("BT_136t");
        Check(msshi.ChooseOne && msshi.ChooseOneOptions[0] == "BT_136ta" && msshi.ChooseOneOptions[1] == "BT_136tb",
            "Msshi'fn Prime lists its two options in the order of the text");
    }

    private static void ShufflesThreePrimes()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        int deckBefore = player.DeckZone.Count;
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.DeckZone.Count == deckBefore + 3 && player.DeckZone.Count(c => Primes.Contains(c.Card.Id)) == 3,
            $"three Prime legendaries shuffled into the deck ({deckBefore} -> {player.DeckZone.Count}): {string.Join(", ", player.DeckZone.Select(c => c.Card.Id))}");
    }

    private static void MurgurgleSummonsFourMurlocs()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, "BT_019t");
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, "BT_019t"));
        Check(player.BoardZone.Count == 5 && player.BoardZone.Skip(1).All(m => m.Card.IsRace(Race.MURLOC) && m.HasDivineShield),
            $"four random Murlocs with Divine Shield: {Board(player)}");
    }

    private static void VashjDrawsDiscountedSpells()
    {
        // 牌库顶三张火球（4 费）：战吼抽三张、每张减 3 费到 1 费。
        var game = MechanicProof.NewGame(MechanicProof.Deck("CS2_029", "CS2_029", "CS2_029", "BT_109t", MechanicProof.Wisp),
            MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, "BT_109t");
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 7);
        MechanicProof.Play(player, MechanicProof.InHand(player, "BT_109t"));
        var spells = player.HandZone.Where(p => p.Card.Type == CardType.SPELL).ToList();
        Check(spells.Count == 3 && spells.All(p => p.Card.Id == "CS2_029" && p.Cost == 1),
            $"three Fireballs drawn, each cost 3 less (4 -> 1): {string.Join(", ", player.HandZone.Select(p => p.Card.Id + ":" + p.Cost))}");
    }

    private static void KargathGainsArmorOnKill()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.Summon(player, "BT_123t");
        var kargath = player.BoardZone[0];
        Check(kargath.Card.Id == "BT_123t" && kargath.AttackDamage == 10 && kargath.Health == 10, "Kargath Prime is a 10/10");
        LeagueCardsProof.Summon(opponent, MechanicProof.Taunt);
        var foe = opponent.BoardZone[0];
        int armorBefore = player.Hero.Armor;
        Check(game.Process(MinionAttackTask.Any(player, kargath, foe)), "Kargath Prime attacks the 3/5 Taunt");
        Check(foe.Zone != opponent.BoardZone && player.Hero.Armor == armorBefore + 10,
            $"attacked and killed a minion: armor {armorBefore} -> {player.Hero.Armor}");
    }

    private static void MsshiPrimeChooseOne()
    {
        // 第一个选项：召唤 9/9 嘲讽的真菌守卫。
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, "BT_136t");
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        var msshi = MechanicProof.InHand(player, "BT_136t");
        var optionPlays = MechanicProof.Finds(player, SabberStoneCore.Tasks.PlayerTasks.PlayerTaskType.PLAY_CARD, msshi);
        Check(optionPlays.Length == 2, $"the Choose One play offers two options: {optionPlays.Length}");
        Check(game.Process(optionPlays[0]), "the first option is played");
        Check(player.BoardZone.Count == 2 && player.BoardZone[1].Card.Id == "BT_136tt"
            && player.BoardZone[1].AttackDamage == 9 && player.BoardZone[1].Health == 9 && player.BoardZone[1].HasTaunt,
            $"the first option summons the 9/9 Fungal Guardian with Taunt: {Board(player)}");
    }

    private static void ReliquaryElusiveOnOpponentTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.Summon(player, "BT_197t");
        var reliquary = player.BoardZone[0];
        Check(reliquary.HasTaunt && reliquary[(GameTag)1211] == 0, "Reliquary Prime has Taunt and is targetable on its own turn");
        MechanicProof.EndTurn(player);
        Check(reliquary[(GameTag)1211] == 1, $"Elusive armed at the end of its own turn: tag1211={reliquary[(GameTag)1211]}");
        MechanicProof.EndTurn(opponent);
        Check(reliquary[(GameTag)1211] == 0, "Elusive removed at the start of its own turn");
    }

    private static void ZixorSummonsThreeCopies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, "BT_210t");
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, "BT_210t"));
        Check(player.BoardZone.Count == 4 && player.BoardZone.Count(m => m.Card.Id == "BT_210t") == 4,
            $"three copies of Zixor Prime join it: {Board(player)}");
    }

    private static void KanrethadOnlyDeadDemons()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Raptor));
        MechanicProof.Damage(game, player.BoardZone[0], 2);
        Check(game.HistoryFacts.Query.Deaths().Any(f => f.ControllerId == player.Id), "the Raptor died and is in the history");
        LeagueCardsProof.Summon(player, "BT_309t");
        // 没有恶魔死过（Raptor 是野兽）：什么都不召唤。
        Check(player.BoardZone.Count == 1, $"no demons died, nothing summoned: {Board(player)}");
    }

    private static void AkamaStaysStealthed()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.Summon(player, "BT_713t");
        var akama = player.BoardZone[0];
        Check(akama.HasStealth, "Akama Prime is stealthed from its definition");
        LeagueCardsProof.Summon(opponent, MechanicProof.Golem);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(game.Process(MinionAttackTask.Any(player, akama, opponent.BoardZone[0])), "Akama Prime attacks");
        Check(akama.HasStealth, "still stealthed after the attack: Permanently Stealthed");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("envoy-rustwix", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Envoy Rustwix was played in the smoke games");
        Console.WriteLine("  Envoy Rustwix was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
