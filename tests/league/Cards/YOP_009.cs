// 开赛集结检查空位，只复活实际死亡的友方随从。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class RallyProof
{
    [GroupProof("card-YOP_009")]
    internal static void Run()
    {
        const string rally = "YOP_009";
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, rally, Raptor);
        Mana(player, 10);
        Check(Generic.DiscardBlock(player, InHand(player, Raptor)), "a discarded minion enters the graveyard");
        Damage(game, LeagueCardsProof.Summon(player, Boar), 99);
        Play(player, InHand(player, rally));
        Check(player.BoardZone.Single().Card.Id == Boar, "Rally skips discarded minions");

        SetHand(player, rally);
        for (int i = 0; i < 6; i++) LeagueCardsProof.Summon(player, Wisp);
        Mana(player, 10);
        Check(player.BoardZone.IsFull && Finds(player, PlayerTaskType.PLAY_CARD, InHand(player, rally)).Length == 0,
            "Rally cannot be played on a full board");
        Damage(game, player.BoardZone.First(m => m.Card.Id == Wisp), 99);
        Play(player, InHand(player, rally));
        Check(player.BoardZone.IsFull && player.BoardZone.Count(m => m.Card.Id == Boar) == 2,
            "one available slot is enough for Rally to revive the one-cost minion");
    }
}
