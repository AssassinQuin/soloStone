using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 邪魂狱卒（CS3_003）：「战吼：使你的对手弃掉一张随从牌。亡语：移回弃掉的牌。」行为在 Sets/League/FelsoulJailer.cs，
// 以前只在批量的数组里，没有自己的断言。来源是 2026-12-13 夜并进 main（类 D、E、C）之后重打的 39,060 局（追踪表第 3 节）：
// 恩佐斯的操纵让活着的狱卒先触发了一次亡语，牌回了对手的手里；对手把它打出去，它死了，躺回墓地；狱卒真的死时又把同一个
// 实体移回手牌，带着致命伤，再打出来是 -1 血留在场上（1 局）。
// 弃掉的那张还是「弃掉时的那张」才移回：还在对手的墓地，而且没有上过场；一张牌只移回一次。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class FelsoulJailerProof
{
    private const string Id = "CS3_003", Nzoth = "BE_017", Mastery = "BE_017t4", Boar = MechanicProof.Boar;

    private static void Check(bool value, string message) => MechanicProof.Check(value, message);

    [GroupProof("card-CS3_003")]
    internal static void Run()
    {
        Numbers();
        BattlecryDiscardsAMinion();
        DeathrattleReturnsTheDiscardedCard();
        ReturnedEarlyThenPlayedIsNotReturnedAgain();
        Console.WriteLine("PASS card-CS3_003: Felsoul Jailer is a 5 mana 4/6 Demon whose Battlecry makes the opponent discard one"
            + " minion; its Deathrattle puts that card back into the opponent's hand, the card it was; a card returned while the"
            + " Jailer was still alive, then played and killed, is not returned a second time");
    }

    // 卡表数值：5 费 4/6，恶魔。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 5 && card.ATK == 4 && card.Health == 6 && card.Implemented,
            $"Felsoul Jailer is a 5 mana 4/6: {card.Cost} mana {card.ATK}/{card.Health}");
    }

    // 对手手里只有一张随从牌（野猪）和一张硬币：战吼弃掉的就是野猪，硬币留着，狱卒记下了它。
    private static void BattlecryDiscardsAMinion()
    {
        var game = JailerPlayed(out var jailer, out var boar);
        Check(boar.Zone == game.Player1.GraveyardZone && MechanicProof.Hand(game.Player1).SequenceEqual(new[] { MechanicProof.Coin })
            && jailer.Zone == game.Player2.BoardZone,
            $"the Battlecry discards the opponent's only minion: the Boar is in {boar.Zone?.Type}, the opponent holds"
            + $" [{string.Join(", ", MechanicProof.Hand(game.Player1))}]");
    }

    // 狱卒死了：弃掉的那张（同一个实体）回到对手手里，打出去还是一头完好的野猪。
    private static void DeathrattleReturnsTheDiscardedCard()
    {
        var game = JailerPlayed(out var jailer, out var boar);
        Die(jailer);
        var foe = game.Player1;
        Check(jailer.Zone == game.Player2.GraveyardZone && boar.Zone == foe.HandZone
            && MechanicProof.Hand(foe).SequenceEqual(new[] { MechanicProof.Coin, Boar }),
            $"the Deathrattle puts the discarded card back into the opponent's hand: the Boar is in {boar.Zone?.Type},"
            + $" the opponent holds [{string.Join(", ", MechanicProof.Hand(foe))}]");
        MechanicProof.EndTurn(game.Player2);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, boar);
        Check(boar.Zone == foe.BoardZone && boar[GameTag.DAMAGE] == 0 && boar.Health == 1 && !boar.ToBeDestroyed,
            $"the returned card plays as the minion it is: {boar[GameTag.ATK]}/{boar.Health} on the board with"
            + $" {boar[GameTag.DAMAGE]} damage");
    }

    // 那一局走过的路：操纵让活着的狱卒先触发亡语，野猪回了手；对手把它打出去，它死了；狱卒真的死了，什么也不移回。
    private static void ReturnedEarlyThenPlayedIsNotReturnedAgain()
    {
        var game = JailerPlayed(out var jailer, out var boar);
        var (foe, player) = (game.Player1, game.Player2);
        var nzoth = LeagueCardsProof.Summon(player, Nzoth);
        Use(game, player, nzoth, Mastery, Id);
        Check(boar.Zone == foe.HandZone && foe.HandZone.Count(card => card.Id == boar.Id) == 1,
            $"Mastery on the living Jailer returns the discarded card once: the Boar is in {boar.Zone?.Type}");
        MechanicProof.EndTurn(player);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, boar);
        MechanicProof.Damage(game, boar, 1);
        game.DeathProcessingAndAuraUpdate();
        Check(boar.Zone == foe.GraveyardZone, "the returned Boar is played and dies: " + boar.Zone?.Type);
        MechanicProof.EndTurn(foe);
        Die(jailer);
        Check(jailer.Zone == player.GraveyardZone && boar.Zone == foe.GraveyardZone && foe.HandZone.All(card => card.Id != boar.Id),
            $"the Jailer's own death returns nothing: the dead Boar is in {boar.Zone?.Type}, the opponent's hand lists it"
            + $" {foe.HandZone.Count(card => card.Id == boar.Id)} times");
    }

    // 新开一局，轮到二号玩家，他打出手里唯一的狱卒。一号玩家手里是一张野猪和一张硬币。返回场上的狱卒和那张野猪。
    private static Game JailerPlayed(out Minion jailer, out Minion boar)
    {
        var game = LeagueCardsProof.NewGame(true, Boar);
        var (foe, player) = (game.Player1, game.Player2);
        LeagueCardsProof.SetHand(game, foe, Boar, MechanicProof.Coin);
        boar = (Minion)MechanicProof.InHand(foe, Boar);
        LeagueCardsProof.SetHand(game, player, Id);
        MechanicProof.EndTurn(foe);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        jailer = player.BoardZone.Single(minion => minion.Card.Id == Id);
        return game;
    }

    // 用玩家自己的入口激活恩佐斯并选操纵，再选目标。
    private static void Use(Game game, Controller player, Minion nzoth, string ability, string target)
    {
        var activate = MechanicProof.Find(player, PlayerTaskType.ACTIVATE_OLD_GOD, nzoth);
        Check(activate != null && game.Process(activate), "activating N'Zoth is accepted");
        Check(MechanicProof.Answer(game, player, option => option.Card.Id == ability)?.Card.Id == ability, ability + " is among the abilities offered");
        Check(MechanicProof.PendingOptions(game, player) > 0, ability + " asks for a target");
        Check(MechanicProof.Answer(game, player, option => option is Minion minion && minion.Card.Id == target)?.Card.Id == target,
            target + " is among the targets offered");
    }

    private static void Die(Minion minion)
    {
        minion.ToBeDestroyed = true;
        minion.Game.DeathProcessingAndAuraUpdate();
    }
}
