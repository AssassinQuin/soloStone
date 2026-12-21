using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 「每回合切换」的英雄技能（Actions/SwappingHeroPowerRules）的规则场景。拿来当样本的是孤胆游侠雷诺的七种子弹
// （Sets/League/WW_0700.cs）；卡牌自己的文本在 Cards/WW_0700.cs。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class SwappingHeroPowerProof
{
    private static readonly string[] Bullets = { "WW_0700p1", "WW_0700p2", "WW_0700p3", "WW_0700p4", "WW_0700p5", "WW_0700p6", "WW_0700p7" };
    private const string Arcane = "WW_0700p1", Frost = "WW_0700p2";

    [GroupProof("swapping-hero-power")]
    internal static void Run()
    {
        SwapsAtTheEndOfTheOwnersTurn();
        NotDuringTheOpponentsTurn();
        UsedPowerSwapsToAnUnusedOne();
        AnyPowerIsReplaced();
        PoolOfOne();
    }

    // 用过的技能到回合结束照样换，换上的是没用过的新技能（重演库 2026-12-20 的 19_15_50_05-20 第 85 步、
    // 12_08_18_56_32-13 第 60 步：用了子弹以后回合结束，记录的下一颗 used=false）。
    private static void UsedPowerSwapsToAnUnusedOne()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, Frost);
        MechanicProof.Mana(player, 2);
        Check(game.Process(SabberStoneCore.Tasks.PlayerTasks.HeroPowerTask.Any(player, game.Player2.Hero)),
            "Frost Bullet is used on the enemy hero");
        Check(player.Hero.HeroPower.IsExhausted, "the used power is exhausted");
        Check(game.Player2.Hero.Health == 28, $"Frost Bullet dealt 2: enemy hero {game.Player2.Hero.Health}");
        MechanicProof.EndTurn(player);
        Check(player.Hero.HeroPower.Card.Id != Frost && !player.Hero.HeroPower.IsExhausted,
            $"at the end of the turn it swaps for an unused bullet: {player.Hero.HeroPower.Card.Id},"
            + $" used {player.Hero.HeroPower.IsExhausted}");
    }

    private static void SwapsAtTheEndOfTheOwnersTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, Frost);
        MechanicProof.EndTurn(player);
        string after = player.Hero.HeroPower.Card.Id;
        Check(Bullets.Contains(after) && after != Frost, $"the end of the owner's turn swaps Frost Bullet for another bullet, got {after}");
        Check(player.SetasideZone.Any(p => p is HeroPower power && power.Card.Id == Frost), "the bullet that was in place is set aside");
        Check(player.Hero.HeroPower.ActivatedTrigger != null, "the bullet that arrived carries the swap trigger");
    }

    private static void NotDuringTheOpponentsTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.HeroPower(player, Arcane);
        MechanicProof.EndTurn(player);
        string mine = player.Hero.HeroPower.Card.Id;
        MechanicProof.EndTurn(game.Player2);
        Check(player.Hero.HeroPower.Card.Id == mine, "the opponent's turn does not swap it");
        // 再过六个回合：己方回合结束各换一次、不连续两次相同，对手的回合结束都不换。每次己方回合结束只换一次：局里的英雄技能
        // 实体正好多一个（换下来的那个带着它的触发一起离开），多出来的都在旁区。
        int ends = 1;
        int created = Created(game);
        for (int turn = 0; turn < 6; turn++)
        {
            string before = player.Hero.HeroPower.Card.Id;
            MechanicProof.EndTurn(player);
            ends++;
            string now = player.Hero.HeroPower.Card.Id;
            Check(Bullets.Contains(now) && now != before, $"owner's turn end {ends}: {before} is swapped for another bullet, got {now}");
            Check(Created(game) == created + 1, $"owner's turn end {ends}: exactly one swap ({Created(game) - created} powers created); set aside: "
                + string.Join(", ", player.SetasideZone.OfType<HeroPower>().Select(p => p.Card.Id)));
            created++;
            MechanicProof.EndTurn(game.Player2);
            Check(player.Hero.HeroPower.Card.Id == now, $"after turn {ends}: the opponent's turn end leaves {now} in place");
        }
    }

    private static int Created(Game game) => game.IdEntityDic.Values.OfType<HeroPower>().Count();

    private static void AnyPowerIsReplaced()
    {
        var player = MechanicProof.NewGame().Player1;
        SwappingHeroPowerRules.Replace(player, player.Hero, Bullets);
        Check(Bullets.Contains(player.Hero.HeroPower.Card.Id) && player.Hero.HeroPower.ActivatedTrigger != null,
            "a power that is not one of the pool (the starting Hero Power) is replaced by a bullet that carries the trigger");
    }

    private static void PoolOfOne()
    {
        var player = MechanicProof.NewGame().Player1;
        SwappingHeroPowerRules.Replace(player, player.Hero, new[] { Frost });
        SwappingHeroPowerRules.Replace(player, player.Hero, new[] { Frost });
        Check(player.Hero.HeroPower.Card.Id == Frost, "a pool of one card puts that card in place and does not loop");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
