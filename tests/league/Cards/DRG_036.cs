// 蜡烛巨龙死亡后每次只洗一支蜡烛。
using System.Linq;
using static MechanicProof;

internal static class WaxadredProof
{
    [GroupProof("card-DRG_036")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        int before = player.DeckZone.Count;
        Damage(game, LeagueCardsProof.Summon(player, "DRG_036"), 5);
        Check(player.DeckZone.Count == before + 1 && player.DeckZone.Count(c => c.Card.Id == "DRG_036t") == 1
            && !game.Player2.DeckZone.Any(c => c.Card.Id == "DRG_036t"), "only the owner receives one candle");
    }
}
