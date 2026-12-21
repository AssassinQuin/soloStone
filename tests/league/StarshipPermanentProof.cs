using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 星舰的在场实体（Actions/StarshipRules 的 WaitingShip）：首个配件死去时召唤上场占格、后续配件的基线攻血累加到
// 同一艘上、发射把等待的船顶替离场、发射后下一张配件再召新船、满场时召唤停（只记账）。规则出处写在
// StarshipRules 的说明里；实机证据是重演库 game-2026_12_14_19_14_53-04 第 21/22 步（SC_999t 占 1 号位、
// 1/1=SC_405 定义行基线值；7/7 的配件死掉，船带的是基线值不是死时的加成值）。星舰规则的其余场景在 StarshipProof。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class StarshipPermanentProof
{
    private const string Capacitor = "SC_405";
    private const string CapacitorEnchant = "SC_405e";
    private const string Wisp = MechanicProof.Wisp;

    [GroupProof("starship-permanent")]
    internal static void Run()
    {
        FirstDeathSummonsTheWaitingShip();
        SecondDeathAccumulatesOnTheSameShip();
        LaunchReplacesTheWaitingShip();
        ANewShipWaitsAfterALaunch();
        TheWaitingShipIsABoardMinion();
        TheLedgerSurvivesTheShipsDeath();
        CloneKeepsTheWaitingShip();
        FullBoardLaunches();
        FullBoardHoldsTheSummonBack();
        Console.WriteLine("PASS starship-permanent: the waiting Starship is a real board minion from the first dead"
            + " piece's slot with the pieces' definition stats, launch replaces it in place, the next piece starts a new one");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    private static Minion Summon(Controller owner, string id) => LeagueCardsProof.Summon(owner, id);

    private static void Grow(Minion piece, int times)
    {
        for (int i = 0; i < times; i++)
            Generic.AddEnchantmentBlock(piece.Game, Cards.FromId(CapacitorEnchant), piece, piece);
    }

    private static PlayerTask LaunchOption(Controller player) =>
        player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.LAUNCH_STARSHIP);

    private static void Kill(Game game, Minion minion) => MechanicProof.Damage(game, minion, 99);

    // 首个配件死去：等待发射的船上场，占配件的位子，带定义行的基线值（长大的配件也一样——记录 21/22 步：
    // 7/7 的电容器死掉，上场的 SC_999t 是 1/1）。
    private static void FirstDeathSummonsTheWaitingShip()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var wisp = Summon(owner, Wisp);   // 0 号位
        var piece = Summon(owner, Capacitor);   // 1 号位
        Grow(piece, 2);
        Check(piece.AttackDamage == 3 && piece.BaseHealth == 3, "the piece grew to 3/3 before it died");
        MechanicProof.Damage(game, piece, 9);
        var waiting = StarshipRules.WaitingShip(owner);
        Check(waiting != null && waiting.Card.Id == StarshipRules.ShipCard(owner),
            "the first dead piece summons the waiting starship for its owner");
        Check(owner.BoardZone.Count == 2 && waiting.ZonePosition == 1,
            "the waiting ship occupies the dead piece's board slot");
        Check(waiting.AttackDamage == 1 && waiting.BaseHealth == 1 && waiting.Damage == 0,
            "the waiting ship carries the piece's definition stats, not the grown ones (record steps 21/22: a 7/7 piece left a 1/1 ship)");
        Check(StarshipRules.Pieces(owner) == 1 && StarshipRules.Attack(owner) == 1 && StarshipRules.Health(owner) == 1
            && StarshipRules.Building(owner),
            "the ledger holds the same definition stats and says a starship is being built");
        Check(waiting.IsExhausted, "the waiting ship is summoned exhausted like any minion");
        Check(waiting[StarshipRules.PermanentMark] == 1 && wisp[StarshipRules.PermanentMark] == 0,
            "only the waiting ship carries the permanent mark");
    }

    // 后续配件死去：同一艘船（同一实体）把新配件的基线攻血累加上去，不新召。
    private static void SecondDeathAccumulatesOnTheSameShip()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var first = Summon(owner, Capacitor);
        var second = Summon(owner, Capacitor);
        Grow(second, 1);
        Check(second.AttackDamage == 2 && second.BaseHealth == 2, "the second piece grew to 2/2 before it died");
        MechanicProof.Damage(game, first, 5);
        var waiting = StarshipRules.WaitingShip(owner);
        Check(waiting != null && waiting.AttackDamage == 1 && waiting.BaseHealth == 1,
            "the first piece's death left one waiting ship at 1/1");
        MechanicProof.Damage(game, second, 5);
        var after = StarshipRules.WaitingShip(owner);
        Check(after != null && after.Id == waiting.Id,
            "the second dead piece updates the same waiting ship, it does not summon a new one");
        Check(owner.BoardZone.Count == 1 && after.ZonePosition == waiting.ZonePosition,
            "still exactly one starship entity, still in its slot");
        Check(after.AttackDamage == 2 && after.BaseHealth == 2,
            "the second piece adds its definition stats (1/1 + 1/1 = 2/2), the grown ones stay behind (record steps 21/22)");
        Check(StarshipRules.Pieces(owner) == 2 && StarshipRules.Attack(owner) == 2 && StarshipRules.Health(owner) == 2,
            "the ledger sums both pieces' definition stats");
    }

    // 发射：等待的船离场（不是死亡，进 setaside），合体随从按它的位子进场，账清了，5 费照付。
    private static void LaunchReplacesTheWaitingShip()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var piece = Summon(owner, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        var waiting = StarshipRules.WaitingShip(owner);
        int slot = waiting.ZonePosition;
        MechanicProof.Mana(owner, 10);
        var launch = (LaunchStarshipTask)LaunchOption(owner);
        Check(launch != null, "the launch is offered with the waiting ship on board");
        Check(game.Process(launch), "the launch is accepted");
        Check(StarshipRules.WaitingShip(owner) == null, "the waiting ship is gone from the board");
        Check(waiting[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            "the waiting ship left the game without dying (setaside, REMOVEDFROMGAME)");
        var ship = owner.BoardZone.FirstOrDefault(m => StarshipRules.IsShip(m.Card.Id));
        Check(ship != null && ship.Id != waiting.Id && ship.ZonePosition == slot,
            "the launched ship is a new entity in the waiting ship's slot");
        Check(ship.AttackDamage == 1 && ship.BaseHealth == 1 && ship.Damage == 0,
            "the launched ship carries the ledger sums");
        Check(owner.RemainingMana == 5, "launching paid 5 mana");
        Check(!StarshipRules.Building(owner) && StarshipRules.Pieces(owner) == 0,
            "the ledger cleared with the launch");
    }

    // 发射后下一张配件死去：一艘新的等待船（进度重置，不带上一艘的任何东西）。
    private static void ANewShipWaitsAfterALaunch()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var piece = Summon(owner, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        var waiting = StarshipRules.WaitingShip(owner);
        MechanicProof.Mana(owner, 10);
        Check(game.Process((LaunchStarshipTask)LaunchOption(owner)), "the launch is accepted");
        var combined = owner.BoardZone.First(m => StarshipRules.IsShip(m.Card.Id));
        var next = Summon(owner, Capacitor);
        MechanicProof.Damage(game, next, 5);
        var fresh = StarshipRules.WaitingShip(owner);
        Check(fresh != null && fresh.Id != combined.Id && fresh.Id != waiting.Id,
            "the next dead piece summons a fresh waiting ship, not the launched one");
        Check(fresh.AttackDamage == 1 && fresh.BaseHealth == 1,
            "the fresh waiting ship holds only the new piece's stats, nothing carried over");
        Check(StarshipRules.Pieces(owner) == 1 && StarshipRules.Attack(owner) == 1,
            "the restarted ledger holds one piece");
    }

    // 等待的船是普通随从：对面的随从打得着它（记录 21/22 步：SC_999t 占位、随局面移动、按普通随从结算）。
    private static void TheWaitingShipIsABoardMinion()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var first = Summon(owner, Capacitor);
        var second = Summon(owner, Capacitor);
        MechanicProof.Damage(game, first, 5);
        MechanicProof.Damage(game, second, 5);
        var waiting = StarshipRules.WaitingShip(owner);
        Check(waiting.AttackDamage == 2 && waiting.BaseHealth == 2, "two pieces built a 2/2 waiting ship");
        MechanicProof.EndTurn(owner);
        var wisp = Summon(game.Player2, Wisp);
        wisp.IsExhausted = false;
        var attack = MechanicProof.Find(game.Player2, PlayerTaskType.MINION_ATTACK, wisp, waiting);
        Check(attack != null, "the waiting ship is a legal attack target for the opponent");
        Check(game.Process(attack), "the attack against the waiting ship is accepted");
        Check(waiting.Damage == wisp.AttackDamage && waiting.Zone == owner.BoardZone,
            "the waiting ship took the hit like any minion and stayed on the board");
        Check(StarshipRules.Pieces(owner) == 2, "the ledger is untouched by damage to the ship");
    }

    // 等待的船被杀掉：账还在；下一张死掉的配件把它带全部配件重新召回来。
    private static void TheLedgerSurvivesTheShipsDeath()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var first = Summon(owner, Capacitor);
        var second = Summon(owner, Capacitor);
        MechanicProof.Damage(game, first, 5);
        MechanicProof.Damage(game, second, 5);
        var waiting = StarshipRules.WaitingShip(owner);
        Kill(game, waiting);
        Check(StarshipRules.WaitingShip(owner) == null, "the waiting ship died and left the board");
        Check(StarshipRules.Pieces(owner) == 2 && StarshipRules.Attack(owner) == 2 && StarshipRules.Health(owner) == 2,
            "the ledger survives the waiting ship's death");
        var third = Summon(owner, Capacitor);
        MechanicProof.Damage(game, third, 5);
        var recalled = StarshipRules.WaitingShip(owner);
        Check(recalled != null && recalled.Id != waiting.Id && recalled.AttackDamage == 3 && recalled.BaseHealth == 3,
            "the next dead piece recalls a waiting ship carrying every recorded piece");
    }

    // 账和等待的船一起进克隆（模拟器、检索都看得到它们）。
    private static void CloneKeepsTheWaitingShip()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var piece = Summon(owner, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        var waiting = StarshipRules.WaitingShip(owner);
        var clone = game.CloneForSimulation(1);
        var cloned = StarshipRules.WaitingShip(clone.Player1);
        Check(cloned != null && cloned.Card.Id == waiting.Card.Id && cloned.AttackDamage == 1 && cloned.BaseHealth == 1,
            "a clone of the game keeps the waiting ship on the board");
        Check(StarshipRules.Pieces(clone.Player1) == 1 && StarshipRules.Attack(clone.Player1) == 1,
            "the clone keeps the starship ledger too");
    }

    // 满场发射：等待的船在场时发射照给（它被合体随从顶替，不用空格）；船不在场而满员时发射不给。
    private static void FullBoardLaunches()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var piece = Summon(owner, Capacitor);
        MechanicProof.Damage(game, piece, 5);
        for (int i = 0; i < 6; i++) Summon(owner, Wisp);
        Check(owner.BoardZone.IsFull && StarshipRules.WaitingShip(owner) != null,
            "the board is full and the waiting ship holds one of the slots");
        MechanicProof.Mana(owner, 10);
        Check(LaunchOption(owner) != null, "launch is offered on a full board while the ship waits");
        Check(game.Process((LaunchStarshipTask)LaunchOption(owner)), "the launch is accepted");
        Check(owner.BoardZone.Count == 7 && StarshipRules.WaitingShip(owner) == null,
            "the launched ship took the waiting ship's slot, the board stayed full");

        // 船不在场而满员：合体随从没有位子进来，发射不给。先攒出这张局面：
        // 合体船死掉（不是配件，账不动）→ 配件进来死掉（船被补召，满场）→ 船死掉 → 小精灵补上空格。
        var combined = owner.BoardZone.First(m => StarshipRules.IsShip(m.Card.Id));
        Kill(game, combined);
        var next = Summon(owner, Capacitor);
        MechanicProof.Damage(game, next, 5);
        Check(StarshipRules.WaitingShip(owner) != null, "the piece's death recalled the waiting ship");
        Kill(game, StarshipRules.WaitingShip(owner));
        Summon(owner, Wisp);
        Check(owner.BoardZone.IsFull && StarshipRules.WaitingShip(owner) == null && StarshipRules.Pieces(owner) == 1,
            "full board, no waiting ship, one piece on the ledger");
        Check(LaunchOption(owner) == null, "launch is not offered on a full board without a waiting ship");
    }

    // 满场时召唤停：配件死掉时战场总是先空出了它自己的格子（死者先离开战场，召唤在结算点之后），
    // 这条护栏在实际对局里到不了；白盒直接调一次结算点把它钉住——账照记、船不召。
    private static void FullBoardHoldsTheSummonBack()
    {
        var game = MechanicProof.NewGame();
        var owner = game.Player1;
        var piece = Summon(owner, Capacitor);
        for (int i = 0; i < 6; i++) Summon(owner, Wisp);
        Check(owner.BoardZone.IsFull, "the board is full");
        StarshipRules.AfterMinionDeaths(game, new[] { piece }, null);
        Check(StarshipRules.Pieces(owner) == 1 && StarshipRules.Attack(owner) == 1 && StarshipRules.Health(owner) == 1,
            "a piece dying on a full board is still recorded on the ledger");
        Check(StarshipRules.WaitingShip(owner) == null && owner.BoardZone.Count == 7,
            "the summon is held back on a full board (nothing entered the board)");
        MechanicProof.Mana(owner, 10);
        Check(LaunchOption(owner) == null, "no launch is offered without a waiting ship on a full board");
    }
}
