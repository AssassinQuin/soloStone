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

// 星舰（Actions/StarshipRules）的规则，一条一个场景；规则出处写在 StarshipRules 的说明里，最后是冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class StarshipProof
{
    private const string Capacitor = "SC_405";
    private const string CapacitorEnchant = "SC_405e";
    private const string Hellion = "SC_412";
    private const string Hellbat = "SC_412t";
    private const string Battlecruiser = "SC_999t";
    private const string ExilesHope = "GDB_100t2";
    private const string Wisp = "CS2_231";
    private const string Brewmaster = "EX1_049";   // 年轻的酒仙：战吼把一个友方随从回手（引擎自己的回手路，TitanProof 用过）
    private const string ParrotSanctuary = "VAC_409";   // 猎人地标：凑「地标和随从同一批死」的混合结算

    [GroupProof("starship")]
    internal static void Run()
    {
        NoRecordBeforeADeath();
        FirstDeathRecords();
        TwoPiecesAddUp();
        OpponentsPieceDoesNotCount();
        RemovedOrReturnedIsNotADeath();
        MixedSettlementSite();
        LaunchOffer();
        LaunchSummonsAndRunsEffects();
        ShipIsExhaustedThenAttacks();
        RecordClearedAndANewShipStarts();
        LaunchedFlagStays();
        CloneKeepsTheRecord();
        HellionTransforms();
        LaunchEffectsRunPerPiece();
        ShipTokens();
        Smoke();
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private static Game NewGame() => MechanicProof.NewGame();

    // 圣骑士对局（一号玩家的英雄职业摆成圣骑士）：发射出去的是战列巡航舰（机械）。
    private static Game PaladinGame()
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, Player1HeroClass = CardClass.PALADIN,
            Player1Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(Wisp), 30).ToList() });
        game.StartGame();
        return game;
    }

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Grow(Minion piece, int times)
    {
        for (int i = 0; i < times; i++)
            Generic.AddEnchantmentBlock(piece.Game, Cards.FromId(CapacitorEnchant), piece, piece);
    }

    private static PlayerTask LaunchOption(Controller player) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.LAUNCH_STARSHIP);

    private static void Launch(Controller player)
    {
        var task = LaunchOption(player);
        Check(task != null, "the launch option is listed");
        Check(player.Game.Process(task), "launch is accepted");
    }

    private static Minion Ship(Controller owner) => owner.BoardZone.FirstOrDefault(m => StarshipRules.IsShip(m.Card.Id));

    // 一张配件都没死：没有账、不算「正在攒星舰」、也没有发射这个动作。
    private static void NoRecordBeforeADeath()
    {
        var game = NewGame();
        MechanicProof.Mana(game.Player1, 10);
        Check(StarshipRules.Pieces(game.Player1) == 0 && StarshipRules.Attack(game.Player1) == 0
            && StarshipRules.Health(game.Player1) == 0 && !StarshipRules.Building(game.Player1)
            && !StarshipRules.LaunchedThisGame(game.Player1), "no starship record before a piece dies");
        Check(LaunchOption(game.Player1) == null, "launch is not offered before a piece dies");
        // 一个死掉的不是配件的随从也不记账。
        var wisp = Summon(game.Player1, Wisp);
        MechanicProof.Damage(game, wisp, 5);
        Check(StarshipRules.Pieces(game.Player1) == 0, "a minion without the piece mechanic does not count");
    }

    // 第一张配件死去，账上就有了它的基线攻血（1/1 的电容器死时值和基线值相同；长大的看 TwoPiecesAddUp）。
    private static void FirstDeathRecords()
    {
        var game = NewGame();
        var piece = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        Check(StarshipRules.Pieces(game.Player1) == 1 && StarshipRules.Attack(game.Player1) == 1
            && StarshipRules.Health(game.Player1) == 1 && StarshipRules.Building(game.Player1),
            "the first dead piece is recorded with the stats it died at");
    }

    // 两张累加；长大过的那张按定义行的基线值记（附魔 +1/+1 挂了两层，死时 3/3，进船的是 1/1）。
    // 实机证据：重演库 game-2026_12_14_19_14_53-04 第 21/22 步——7/7 的电容器死掉，上场的 SC_999t 是 1/1。
    private static void TwoPiecesAddUp()
    {
        var game = NewGame();
        var plain = Summon(game.Player1, Capacitor);
        var grown = Summon(game.Player1, Capacitor);
        Grow(grown, 2);
        Check(grown.AttackDamage == 3 && grown.BaseHealth == 3, "the grown piece is 3/3 before it dies");
        MechanicProof.Damage(game, grown, 9);
        MechanicProof.Damage(game, plain, 5);
        Check(StarshipRules.Pieces(game.Player1) == 2 && StarshipRules.Attack(game.Player1) == 2
            && StarshipRules.Health(game.Player1) == 2,
            "two pieces add up, each at its definition stats (the grown one's buffs stay behind, record steps 21/22)");
    }

    // 对方的配件记对方的账，不记我的。
    private static void OpponentsPieceDoesNotCount()
    {
        var game = NewGame();
        var mine = Summon(game.Player1, Capacitor);
        var theirs = Summon(game.Player2, Capacitor);
        MechanicProof.Damage(game, theirs, 5);
        Check(StarshipRules.Pieces(game.Player2) == 1 && StarshipRules.Pieces(game.Player1) == 0,
            "the opponent's dead piece counts for them, not for me");
        MechanicProof.Damage(game, mine, 5);
        Check(StarshipRules.Pieces(game.Player1) == 1, "my piece counts for me afterwards");
    }

    // 不是死亡就不记账：移出对局（To the Void! 那条路）和回手都不算。
    private static void RemovedOrReturnedIsNotADeath()
    {
        var game = NewGame();
        var banished = Summon(game.Player1, Capacitor);
        Generic.RemoveMinionFromGame(banished);
        game.DeathProcessingAndAuraUpdate();
        Check(StarshipRules.Pieces(game.Player1) == 0, "a piece removed from the game is not a death");

        MechanicProof.Mana(game.Player1, 10);
        MechanicProof.SetHand(game.Player1, Brewmaster);
        var returned = Summon(game.Player1, Capacitor);
        MechanicProof.Play(game.Player1, MechanicProof.InHand(game.Player1, Brewmaster), returned);
        Check(returned.Zone == game.Player1.HandZone, "the brewmaster returned the piece to hand");
        Check(StarshipRules.Pieces(game.Player1) == 0, "a piece returned to hand is not a death");
    }

    // 第二个结算点（Game.ResolveMixedBoardDeaths：地标和随从同一批死）也记账。
    private static void MixedSettlementSite()
    {
        var game = NewGame();   // 一号玩家是猎人，VAC_409 是猎人地标
        MechanicProof.Mana(game.Player1, 10);
        MechanicProof.SetHand(game.Player1, ParrotSanctuary);
        MechanicProof.Play(game.Player1, MechanicProof.InHand(game.Player1, ParrotSanctuary));
        var location = game.Player1.BoardZone.GetLocations().Single(l => l.Card.Id == ParrotSanctuary);
        Check(location != null, "the location is on the board");
        var piece = Summon(game.Player1, Capacitor);
        location.ToBeDestroyed = true;
        MechanicProof.Damage(game, piece, 5);
        Check(location.Zone != game.Player1.BoardZone, "the location retired in the same batch");
        Check(StarshipRules.Pieces(game.Player1) == 1 && StarshipRules.Attack(game.Player1) == 1,
            "the mixed death batch (locations and minions) records the piece too");
    }

    // 发射这一动作什么时候给：至少一张配件、5 费在手；4 费不给。配件死掉的瞬间船已经上场占了一个格
    // （满场的发射矩阵在 StarshipPermanentProof.FullBoardLaunches：船在场等待时满场也给发射，船不在场不给）。
    private static void LaunchOffer()
    {
        var game = NewGame();
        var piece = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        Check(StarshipRules.WaitingShip(game.Player1) != null && game.Player1.BoardZone.Count == 1,
            "the dead piece left a waiting ship holding a board slot");
        MechanicProof.Mana(game.Player1, 10);
        Check(game.Player1.Options().Count(t => t.PlayerTaskType == PlayerTaskType.LAUNCH_STARSHIP) == 1,
            "exactly one launch option at 10 mana");
        MechanicProof.Mana(game.Player1, 4);
        Check(LaunchOption(game.Player1) == null, "launch is not offered at 4 mana");
    }

    // 发射：召唤船（圣骑士是战列巡航舰），攻血是配件总和；发射效果以船为来源再跑（一个配件、三个其他友方随从：和 +3/+3）。
    private static void LaunchSummonsAndRunsEffects()
    {
        var game = PaladinGame();
        for (int i = 0; i < 3; i++) Summon(game.Player1, Wisp);
        var piece = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        MechanicProof.Mana(game.Player1, 10);
        Check(((LaunchStarshipTask)LaunchOption(game.Player1)).Ship.Id == Battlecruiser,
            "a paladin launches the Battlecruiser");
        Launch(game.Player1);
        var ship = Ship(game.Player1);
        Check(ship != null && ship.Card.Id == Battlecruiser, "launching summons the ship");
        // 一张 1/1 的和是 1/1，发射效果（每个其他友方随从 +1/+1）对着船上数：船 + 3 个小精灵 = 3 个其他随从 → 4/4。
        Check(ship.AttackDamage == 4 && ship.BaseHealth == 4 && ship.Damage == 0,
            "the ship carries the summed stats, grown by its own launch effect (1/1 + 3/+3)");
        Check(game.Player1.RemainingMana == 5, "launching paid 5 mana");
    }

    // 记了两张配件就各跑各的发射效果（每张配件的效果都算，Wiki「the effects … of each of the owner's Starship Pieces」）。
    private static void LaunchEffectsRunPerPiece()
    {
        var game = PaladinGame();
        for (int i = 0; i < 3; i++) Summon(game.Player1, Wisp);
        var first = Summon(game.Player1, Capacitor);
        var second = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, first, 5);
        MechanicProof.Damage(game, second, 5);
        MechanicProof.Mana(game.Player1, 10);
        Launch(game.Player1);
        var ship = Ship(game.Player1);
        // 和是 2/2；两张电容器各对着 3 个其他友方随从 +3/+3 → 8/8。
        Check(ship.AttackDamage == 8 && ship.BaseHealth == 8,
            "each recorded piece runs its launch effect (2/2 + 3/+3 twice)");
    }

    // 船发射的当回合召唤失调、不能攻击，下一回合照普通随从攻击。
    private static void ShipIsExhaustedThenAttacks()
    {
        var game = PaladinGame();
        var piece = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        MechanicProof.Mana(game.Player1, 10);
        Launch(game.Player1);
        var ship = Ship(game.Player1);
        Check(ship.IsExhausted && !MechanicProof.Finds(game.Player1, PlayerTaskType.MINION_ATTACK, ship).Any(),
            "the ship cannot attack on the turn it is launched");
        MechanicProof.EndTurn(game.Player1);
        MechanicProof.EndTurn(game.Player2);
        var attack = MechanicProof.Find(game.Player1, PlayerTaskType.MINION_ATTACK, ship, game.Player2.Hero);
        Check(attack != null, "the ship can attack on the following turn");
        Check(game.Player1.Game.Process(attack), "the ship's attack is accepted");
        Check(game.Player2.Hero.Damage == ship.AttackDamage, "the ship attacked the enemy hero");
    }

    // 发射清账：下一张死掉的配件开一艘新船，不带上一艘的任何东西；「这局发射过」的旗一直在。
    private static void RecordClearedAndANewShipStarts()
    {
        var game = NewGame();
        var piece = Summon(game.Player1, Capacitor);
        Grow(piece, 1);
        MechanicProof.Damage(game, piece, 9);
        MechanicProof.Mana(game.Player1, 10);
        Launch(game.Player1);
        Check(StarshipRules.Pieces(game.Player1) == 0 && StarshipRules.Attack(game.Player1) == 0
            && StarshipRules.Health(game.Player1) == 0 && !StarshipRules.Building(game.Player1),
            "the record is cleared after the launch");
        Check(StarshipRules.LaunchedThisGame(game.Player1), "the launched-this-game flag is set");
        var next = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, next, 5);
        Check(StarshipRules.Pieces(game.Player1) == 1 && StarshipRules.Attack(game.Player1) == 1
            && StarshipRules.Health(game.Player1) == 1, "the next dead piece starts a fresh ship");
    }

    // 「这局发射过」过了一回合还在（恶火的变身条件看它）。
    private static void LaunchedFlagStays()
    {
        var game = NewGame();
        var piece = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        MechanicProof.Mana(game.Player1, 10);
        Launch(game.Player1);
        MechanicProof.EndTurn(game.Player1);
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.EndTurn(game.Player1);
        MechanicProof.EndTurn(game.Player2);
        Check(StarshipRules.LaunchedThisGame(game.Player1), "the launched flag stays for the rest of the game");
    }

    // 账在控制者的标签上，克隆带着走（记的是定义行基线值：长大的 3/3 死掉，账上是 1/1，记录 21/22 步同款）。
    private static void CloneKeepsTheRecord()
    {
        var game = NewGame();
        var piece = Summon(game.Player1, Capacitor);
        Grow(piece, 2);
        MechanicProof.Damage(game, piece, 9);
        var clone = game.CloneForSimulation(1);
        Check(StarshipRules.Pieces(clone.Player1) == 1 && StarshipRules.Attack(clone.Player1) == 1
            && StarshipRules.Health(clone.Player1) == 1, "a clone of the game keeps the starship record at the definition stats");
    }

    // 恶火：发射那一刻场上的换成恶蝠（清附魔、光环换恶蝠的）、手里的也换（保留手牌里的附魔），
    // 对面的不动；之后打出的（手牌里的新副本、牌库里抽出来的）进战场就是恶蝠，抽到手里时不自己变。
    private static void HellionTransforms()
    {
        var game = PaladinGame();
        var mine = Summon(game.Player1, Hellion);
        var myWisp = Summon(game.Player1, Wisp);
        var theirs = Summon(game.Player2, Hellion);
        var theirWisp = Summon(game.Player2, Wisp);
        Check(myWisp.AttackDamage == 2, "Hellion's aura gives the other friendly minions +1 Attack");
        MechanicProof.SetHand(game.Player1, Hellion);
        // 牌库里的副本：发射不碰它（SetHand 先走，把原来手里的牌挪去牌库底，恶火再放上去、下一抽就是它）。
        LeagueCardsProof.PutOnTop(game.Player1, Hellion);
        var piece = Summon(game.Player1, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        MechanicProof.Mana(game.Player1, 10);
        Launch(game.Player1);

        var bat = game.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == Hellbat);
        Check(bat != null && bat.AttackDamage == 4 && bat.BaseHealth == 4,
            "the board Hellion became a 4/4 Hellbat at launch");
        Check(myWisp.AttackDamage == 3 && myWisp.IsRush, "the Hellbat's aura gives +2 Attack and Rush");
        Check(MechanicProof.Hand(game.Player1).Contains(Hellbat) && !MechanicProof.Hand(game.Player1).Contains(Hellion),
            "the Hellion in hand became a Hellbat");
        Check(theirs.Card.Id == Hellion && theirs.Zone == game.Player2.BoardZone && theirWisp.AttackDamage == 2,
            "the opponent's Hellion does not change");
        Check(game.Player1.DeckZone[game.Player1.DeckZone.Count - 1].Card.Id == Hellion,
            "the copy on top of the deck is not touched at launch");

        // 发射之后从手里打出的，进战场就是恶蝠。
        MechanicProof.Mana(game.Player1, 10);
        var played = MechanicProof.InHand(game.Player1, Hellbat);
        MechanicProof.Play(game.Player1, played);
        Check(game.Player1.BoardZone.Count(m => m.Card.Id == Hellbat) == 2, "a Hellion played after the launch enters as a Hellbat");

        // 牌库里那张抽到手里还是恶火（不在抽牌时变），再打出去才变。
        MechanicProof.EndTurn(game.Player1);
        MechanicProof.EndTurn(game.Player2);   // 一号玩家的回合开始抽走牌库顶那张恶火
        Check(MechanicProof.Hand(game.Player1).Contains(Hellion), "the drawn copy is still a Hellion in hand");
        MechanicProof.Mana(game.Player1, 10);
        MechanicProof.Play(game.Player1, MechanicProof.InHand(game.Player1, Hellion));
        Check(game.Player1.BoardZone.Count(m => m.Card.Id == Hellbat) == 3,
            "the drawn Hellion enters as a Hellbat when played after the launch");
    }

    // 两艘船的卡表数值和登记（每一张新卡一条）。
    private static void ShipTokens()
    {
        MechanicProof.Registered(Capacitor, CapacitorEnchant, Hellion, Hellbat, "SC_412e1", "SC_412e2",
            Battlecruiser, ExilesHope);
        var ship = Cards.FromId(Battlecruiser);
        Check(ship.Cost == 0 && ship[GameTag.ATK] == 0 && ship[GameTag.HEALTH] == 0 && ship.Type == CardType.MINION
            && ship[GameTag.CARDRACE] == 17 && !ship.Collectible,
            "Battlecruiser is an uncollectible 0-cost 0/0 Mech");
        var hope = Cards.FromId(ExilesHope);
        Check(hope.Cost == 0 && hope[GameTag.ATK] == 0 && hope[GameTag.HEALTH] == 0 && hope.Type == CardType.MINION
            && hope.Class == CardClass.NEUTRAL && !hope.Collectible,
            "The Exile's Hope is an uncollectible 0-cost 0/0 neutral minion");
        Check(StarshipRules.IsPiece(Cards.FromId(Capacitor)) && !StarshipRules.IsPiece(Cards.FromId(Hellion)),
            "the piece mechanic tag is on the capacitor only");
    }

    // 冒烟：圣骑士高墙镜子（超级电容器的 dbfId 全牌库最小，两张都在起手），8 局贪心。
    // 让配件死掉的办法是场上互相撞：EDR_469（1 费 3/3）、CORE_GIL_558（2/1）、TIME_056（4/1）、BE_193（1/2）
    // 这些便宜的身体和 1/1 的电容器对撞，两边都在换。局局要打完、发射要发生过、恶火要变过身。
    private static void Smoke()
    {
        int launches = 0;
        bool hellbat = false;
        var run = MechanicProof.SmokeList("starship", SmokeDeck(), (game, task, r) => {
            if (task.PlayerTaskType == PlayerTaskType.LAUNCH_STARSHIP) launches++;
            if (game.Player1.BoardZone.Any(m => m.Card.Id == Hellbat) || game.Player2.BoardZone.Any(m => m.Card.Id == Hellbat))
                hellbat = true;
        }, seeds: 8);
        Check(launches > 0, $"the mirror games launched starships: {launches}");
        Check(hellbat, "a Hellion transformed into a Hellbat in the mirror games");
        Console.WriteLine($"  starship smoke: {launches} launches in 8 greedy games; plays: SC_405 "
            + run.Played.GetValueOrDefault(Capacitor) + ", SC_412 " + run.Played.GetValueOrDefault(Hellion));
    }

    private static DeckList SmokeDeck()
    {
        string[] ids = {
            Capacitor, Hellion, "EDR_469", "TIME_045", "TIME_046", "TIME_050", "TIME_056", "TIME_060",
            "CATA_206", "CATA_208", "JAIL_453", "CORE_GIL_558", "CORE_SCH_605", "BE_193", "DINO_435",
        };
        var counts = new Dictionary<int, int>();
        foreach (string id in ids) counts[Cards.FromId(id).AssetId] = 2;
        var code = DeckSerializer.Serialize(new Deck {
            HeroDbfId = Cards.FromId("HERO_04").AssetId, CardDbfIds = counts, Format = FormatType.FT_WILD }, false);
        return DeckList.FromCode(code, "starship-smoke", "starship smoke");
    }
}
