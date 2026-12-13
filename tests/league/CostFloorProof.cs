using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 费用下限（「卡牌的费用不能少于 (N)」）：引擎费用管理器里和「上限」对称的运算符，在实际费用的出口处夹（Actions/CostRules.AtLeast）。
// 样本是锋鳞（TTN_924，在场时双方手牌里的牌不能少于 2）。规则出处写在 Actions/CostRules.AtLeast 和 Sets/League/TTN_924.cs 的注释里。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CostFloorProof
{
    private const string Razorscale = "TTN_924";
    private const string Coin = MechanicProof.Coin, Wisp = MechanicProof.Wisp, Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor,
        Ogre = MechanicProof.Ogre;
    private const string Frostbolt = "CS2_024", Fireball = "CS2_029", Apprentice = "EX1_608", Preparation = "EX1_145", Loatheb = "FP1_030",
        Expanse = "GDB_142";

    [GroupProof("cost-floor")]
    internal static void Run()
    {
        MechanicProof.Registered(Razorscale);
        EveryCardInBothHandsCostsAtLeastTwo();
        AContinuousReductionStopsAtTheFloor();
        TheHiddenCostIsKept();
        AOneUseReductionStopsAtTheFloor();
        ACostTheCardWorksOutItselfStopsAtTheFloor();
        ItLastsWhileTheDragonIsInPlay();
        ACopyKeepsTheFloor();
    }

    // 场上有锋鳞：双方手牌里的牌，原本少于 2 的都是 2，原本就不少于 2 的不变。
    private static void EveryCardInBothHandsCostsAtLeastTwo()
    {
        var game = NewGame(out var player, out var foe, Razorscale, Coin, Wisp, Boar, Raptor, Ogre);
        Check(Costs(player, Coin, Wisp, Boar, Raptor, Ogre) == "0,0,1,2,6", $"the printed costs: {Costs(player, Coin, Wisp, Boar, Raptor, Ogre)}");
        PlayRazorscale(game, player);
        Check(Costs(player, Coin, Wisp, Boar, Raptor, Ogre) == "2,2,2,2,6",
            $"with Razorscale in play no card costs less than 2: {Costs(player, Coin, Wisp, Boar, Raptor, Ogre)}");
        MechanicProof.SetHand(foe, Coin, Boar, Ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(Costs(foe, Coin, Boar, Ogre) == "2,2,6", $"the opponent's cards too: {Costs(foe, Coin, Boar, Ogre)}");
    }

    // 持续的减费（两个巫师学徒，法术少 2 费）到下限为止。锋鳞页：它压过别的费用效果，谁都不能把牌降到 2 以下。
    private static void AContinuousReductionStopsAtTheFloor()
    {
        var game = NewGame(out var player, out _, Razorscale, Coin, Frostbolt, Fireball, Ogre);
        LeagueCardsProof.Summon(player, Apprentice);
        LeagueCardsProof.Summon(player, Apprentice);
        game.DeathProcessingAndAuraUpdate();
        Check(Costs(player, Coin, Frostbolt, Fireball, Ogre) == "0,0,2,6",
            $"two Sorcerer's Apprentices and no floor: {Costs(player, Coin, Frostbolt, Fireball, Ogre)}");
        PlayRazorscale(game, player);
        Check(Costs(player, Coin, Frostbolt, Fireball, Ogre) == "2,2,2,6",
            $"with the floor the same reduction stops at 2: {Costs(player, Coin, Frostbolt, Fireball, Ogre)}");
    }

    // 隐藏费用保留（Cost 页：下限在所有修正之后才夹）。幸运币的隐藏费用是 -2，夹到 2；洛欧塞布加 5 是加在隐藏费用上：-2 + 5 = 3，不是 7。
    private static void TheHiddenCostIsKept()
    {
        var game = NewGame(out var player, out var foe, Razorscale, Coin);
        LeagueCardsProof.Summon(player, Apprentice);
        LeagueCardsProof.Summon(player, Apprentice);
        game.DeathProcessingAndAuraUpdate();
        PlayRazorscale(game, player);
        Check(Cost(player, Coin) == 2, "the Coin's hidden cost is -2 and it costs 2");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Loatheb);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Loatheb));
        MechanicProof.EndTurn(foe);
        Check(Cost(player, Coin) == 3, $"Loatheb's 5 lands on the hidden cost: 3, got {Cost(player, Coin)}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(Cost(player, Coin) == 2, $"Loatheb's turn over, the floor is back alone: 2, got {Cost(player, Coin)}");
    }

    // 一次性的减费（伺机待发：本回合下一个法术少 2 费）也到下限为止；实际付的钱不少。
    private static void AOneUseReductionStopsAtTheFloor()
    {
        var game = NewGame(out var player, out var foe, Razorscale, Preparation, Frostbolt, Fireball);
        PlayRazorscale(game, player);
        Check(Costs(player, Preparation, Frostbolt, Fireball) == "2,2,4", $"before: {Costs(player, Preparation, Frostbolt, Fireball)}");
        int left = player.RemainingMana, preparation = Cost(player, Preparation);
        MechanicProof.Play(player, MechanicProof.InHand(player, Preparation));
        Check(Costs(player, Frostbolt, Fireball) == "2,2", $"the next spell costs 2 less, and never less than 2: {Costs(player, Frostbolt, Fireball)}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), foe.Hero);
        Check(player.RemainingMana == left - preparation - 2 && foe.Hero.Health == 24,
            $"Fireball was played for 2: {player.RemainingMana} left of {left} after {preparation} and 2; the foe {foe.Hero.Health}");
    }

    // 自己算费用的牌（无界空宇：100 减去本局的事件数）也到下限为止（锋鳞页：27.2.0.183876 修的就是这个）。
    private static void ACostTheCardWorksOutItselfStopsAtTheFloor()
    {
        var game = NewGame(out var player, out _, Razorscale, Expanse);
        foreach (var (events, expected) in new[] { (98, 2), (99, 1), (120, 0) })
        {
            player[GameCountersRules.Drawn] = events;
            game.DeathProcessingAndAuraUpdate();
            Check(Cost(player, Expanse) == expected, $"{events} events and no floor: {expected}, got {Cost(player, Expanse)}");
        }
        PlayRazorscale(game, player);
        Check(Cost(player, Expanse) == 2, $"the same card costs 2 with Razorscale in play, got {Cost(player, Expanse)}");
        // 打出锋鳞本身是一次「打出」事件，费用照实际的事件数走。
        player[GameCountersRules.Drawn] = 50;
        game.DeathProcessingAndAuraUpdate();
        int soFar = 50 + GameCountersRules.Both(game, GameCountersRules.Played);
        Check(Cost(player, Expanse) == 100 - soFar, $"and its own cost above the floor is untouched: {100 - soFar}, got {Cost(player, Expanse)}");
    }

    // 锋鳞死了光环就撤；沉默它也一样。
    private static void ItLastsWhileTheDragonIsInPlay()
    {
        var game = NewGame(out var player, out _, Razorscale, Coin, Wisp, Razorscale);
        var razorscale = PlayRazorscale(game, player);
        Check(Costs(player, Coin, Wisp) == "2,2", "held while it is in play");
        MechanicProof.Damage(game, razorscale, 10);
        game.DeathProcessingAndAuraUpdate();
        Check(razorscale.Zone.Type == Zone.GRAVEYARD && Costs(player, Coin, Wisp) == "0,0",
            $"dead: the cards cost their own cost again: {Costs(player, Coin, Wisp)}");
        razorscale = PlayRazorscale(game, player);
        Check(Costs(player, Coin, Wisp) == "2,2", "a second one holds them again");
        razorscale.Silence();
        game.DeathProcessingAndAuraUpdate();
        Check(Costs(player, Coin, Wisp) == "0,0", "silenced: the aura is gone");
    }

    // 模拟器每一步都复制一局：复制出来的那一局里下限还在。
    private static void ACopyKeepsTheFloor()
    {
        var game = NewGame(out var player, out _, Razorscale, Coin, Wisp, Ogre);
        PlayRazorscale(game, player);
        var copy = game.CloneExact();
        Check(Costs(copy.Player1, Coin, Wisp, Ogre) == "2,2,6", $"a copy of the game keeps the floor: {Costs(copy.Player1, Coin, Wisp, Ogre)}");
    }

    // 新开一局：player 先手，手里从左到右是 hand；法力摆满。
    private static Game NewGame(out Controller player, out Controller foe, params string[] hand)
    {
        var game = MechanicProof.NewGame();
        player = game.Player1;
        foe = game.Player2;
        MechanicProof.SetHand(player, hand);
        MechanicProof.Mana(player, 10);
        return game;
    }

    private static Minion PlayRazorscale(Game game, Controller player)
    {
        var razorscale = (Minion)player.HandZone.First(c => c.Card.Id == Razorscale);
        MechanicProof.Play(player, razorscale);
        Check(razorscale.Zone == player.BoardZone, "Razorscale is in play");
        return razorscale;
    }

    private static string Costs(Controller player, params string[] ids) =>
        string.Join(",", ids.Select(id => Cost(player, id)));

    private static int Cost(Controller player, string id) => player.HandZone.First(c => c.Card.Id == id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
