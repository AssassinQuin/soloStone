using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 流亡者的希望（GDB_100t2，引擎文件 Sets/League/GDB_100t2.cs）：中立的星舰衍生物，Mage/Priest 发射它；
// 定义行 0/0 白板、不可收集、不进池，发射时由 StarshipRules.Launch 把已死配件的攻血总和写进它自己。
// 星舰规则本身的场景在 StarshipProof。
internal static class GDB_100t2Proof
{
    private const string Id = "GDB_100t2";
    private const string Capacitor = "SC_405";
    private const string CapacitorEnchant = "SC_405e";

    [GroupProof("card-GDB_100t2")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        LaunchesFromDeadPieceStats();
        Console.WriteLine("PASS card-GDB_100t2: The Exile's Hope is an uncollectible 0-cost 0/0 neutral vanilla starship token;"
            + " a mage's launch summons it with the summed stats of the dead Starship Pieces");
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Id == Id && card.AssetId == 110094 && card.Cost == 0 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL && card[GameTag.CARDRACE] == 0
            && !card.Collectible && card.Implemented && card.Text != null && card.Text.Contains("Starship"),
            $"The Exile's Hope is an uncollectible 0-cost 0/0 neutral typeless starship: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, dbf {card.AssetId}, class {card.Class}, race {card[GameTag.CARDRACE]}");
        Check(card.Power == null && card.StarshipLaunchTask == null,
            "The Exile's Hope is a white-body token: no power and no launch task of its own");
        // 船不是配件（3568 在配件上）；它是发射出来的结果，并且引擎的随机和发现池永远不生成它。
        Check(StarshipRules.IsShip(Id) && !StarshipRules.IsPiece(card) && DeckbuildingRules.NeverGenerated(Id),
            "The Exile's Hope is a launched ship, not a Starship Piece, and is never generated into any pool");
    }

    // 法师的船是流亡者的希望：配件死掉的瞬间它就作为在场等待的船上场（带定义行基线值——重演库
    // game-2026_12_14_19_14_53-04 第 21/22 步：7/7 的电容器死掉，上场的是 1/1，战吼加成不进船），
    // 发射把它顶替离场、按它的位子召出带着账上总和的船，付 5 费。
    private static void LaunchesFromDeadPieceStats()
    {
        var game = ShipGame(CardClass.MAGE);
        var player = game.Player1;
        Check(StarshipRules.ShipCard(player) == Id, "a mage launches The Exile's Hope as their starship");
        var piece = LeagueCardsProof.Summon(player, Capacitor);
        Grow(piece, 2);
        Check(piece.AttackDamage == 3 && piece.BaseHealth == 3, "the capacitor grew to 3/3 before dying");
        MechanicProof.Damage(game, piece, 9);
        var waiting = StarshipRules.WaitingShip(player);
        Check(waiting != null && waiting.Card.Id == Id && player.BoardZone.Count == 1,
            "the dead piece left The Exile's Hope waiting on the board");
        Check(waiting.AttackDamage == 1 && waiting.BaseHealth == 1,
            "the waiting ship carries the piece's definition stats (1/1), not the grown ones");
        MechanicProof.Mana(player, 10);
        var launch = LaunchOption(player);
        Check(launch != null && ((LaunchStarshipTask)launch).Ship.Id == Id, "the launch option offers The Exile's Hope");
        Check(game.Process(launch), "the launch is accepted");
        Check(StarshipRules.WaitingShip(player) == null, "the waiting ship left the board at the launch");
        var ship = player.BoardZone.SingleOrDefault(m => m.Card.Id == Id);
        Check(ship != null && ship.AttackDamage == 1 && ship.BaseHealth == 1 && ship.Damage == 0,
            $"the launched ship carries the piece's definition stats: {ship?.AttackDamage}/{ship?.BaseHealth} with {ship?.Damage} damage");
        Check(ship.Card.Power == null && !ship.Card.IsRace(Race.MECHANICAL),
            "the launched The Exile's Hope is a typeless vanilla minion");
        Check(player.RemainingMana == 5, $"launching paid 5 mana: {player.RemainingMana} left");
    }

    private static Game ShipGame(CardClass heroClass)
    {
        var game = new Game(new GameConfig {
            RandomSeed = 1, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false,
            FormatType = FormatType.FT_WILD, WildLeague = true, Player1HeroClass = heroClass,
            Player1Deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30).ToList() });
        game.StartGame();
        return game;
    }

    private static void Grow(Minion piece, int times)
    {
        for (int i = 0; i < times; i++)
            Generic.AddEnchantmentBlock(piece.Game, Cards.FromId(CapacitorEnchant), piece, piece);
    }

    private static PlayerTask LaunchOption(Controller player) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.LAUNCH_STARSHIP);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
