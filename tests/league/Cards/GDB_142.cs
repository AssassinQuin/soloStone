using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 无界空宇（GDB_142，引擎文件 Sets/League/GDB_142.cs）：100 费 10/10 的中立传说随从。本局计数的规则场景在 GameCountersProof，
// 这里一张牌一组断言：费用跟着计数走、不少过 0、战吼消灭所有其他随从。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TheCeaselessExpanseProof
{
    private const string Id = "GDB_142";
    private const string Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre;

    [GroupProof("card-GDB_142")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        CostFollowsTheCount();
        CostStopsAtZero();
        BattlecryDestroysEveryOtherMinion();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 100 && card[GameTag.ATK] == 10 && card[GameTag.HEALTH] == 10
            && card[GameTag.BATTLECRY] == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            $"The Ceaseless Expanse is a 100 mana 10/10 neutral legend with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 在手里的费用是 100 减去到现在为止两边抽到、打出、消灭的牌数；抽了、打出了、死人了，费用都跟着动。
    private static void CostFollowsTheCount()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        var card = MechanicProof.InHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(Events(game) == 1 && card.Cost == 99, $"in hand it costs 100 less the events so far (the first player's first-turn draw is one): cost {card.Cost}, events {Events(game)}");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Raptor);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Raptor));
        MechanicProof.EndTurn(foe);
        game.DeathProcessingAndAuraUpdate();
        Check(Events(game) == 4 && card.Cost == 96, $"the other player's draw and play and this player's draw count: cost {card.Cost}, events {Events(game)}");
        var mine = LeagueCardsProof.Summon(player, Raptor);
        var theirs = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Damage(game, mine, 3);
        MechanicProof.Damage(game, theirs, 7);
        game.DeathProcessingAndAuraUpdate();
        Check(Events(game) == 6 && card.Cost == 94, $"a minion that dies on either side counts: cost {card.Cost}, events {Events(game)}");
    }

    private static void CostStopsAtZero()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var card = MechanicProof.InHand(player, Id);
        game.Player2[GameCountersRules.Drawn] = 500;
        game.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 0, $"the cost does not go below zero: {card.Cost}");
    }

    // 战吼：双方场上的其他随从全部消灭（进墓地，走死亡结算），它自己留下。
    private static void BattlecryDestroysEveryOtherMinion()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        foe[GameCountersRules.Drawn] = 90 - Events(game);
        MechanicProof.SetHand(player, Id);
        var card = MechanicProof.InHand(player, Id);
        var mine = LeagueCardsProof.Summon(player, Raptor);
        var ogre = LeagueCardsProof.Summon(player, Ogre);
        var first = LeagueCardsProof.Summon(foe, Raptor);
        var second = LeagueCardsProof.Summon(foe, Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        Check(card.Cost == 10 && MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, card) != null,
            $"with enough events it is offered for 10 mana: cost {card.Cost}");
        int destroyed = Destroyed(player), theirs = Destroyed(foe);
        MechanicProof.Play(player, card);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id && foe.BoardZone.Count == 0,
            $"every other minion is destroyed and the Expanse stays: own board {player.BoardZone.Count}, enemy board {foe.BoardZone.Count}");
        Check(mine.Zone == player.GraveyardZone && ogre.Zone == player.GraveyardZone && first.Zone == foe.GraveyardZone
            && second.Zone == foe.GraveyardZone, "they are destroyed: they lie in the graveyards");
        Check(Destroyed(player) == destroyed + 2 && Destroyed(foe) == theirs + 2,
            $"their deaths count: {Destroyed(player) - destroyed} of this player's, {Destroyed(foe) - theirs} of the other's");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("expanse", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  The Ceaseless Expanse was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static int Events(Game game) => GameCountersRules.Both(game, GameCountersRules.Drawn)
        + GameCountersRules.Both(game, GameCountersRules.Played) + GameCountersRules.Both(game, GameCountersRules.Destroyed);

    private static int Destroyed(Controller player) => GameCountersRules.Of(player, GameCountersRules.Destroyed);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
