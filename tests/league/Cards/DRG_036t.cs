// 巨龙的蜡烛抽到时施放，补抽一张且召唤的新实体仍有亡语。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static MechanicProof;

internal static class WaxadredsCandleProof
{
    [GroupProof("card-DRG_036t")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player);
        var candle = Entity.FromCard(player, Cards.FromId("DRG_036t"));
        player.DeckZone.Add(candle);
        Generic.Draw(player, candle);
        var body = player.BoardZone.Single();
        Check(body.Card.Id == "DRG_036" && body.Health == 5 && body.HasDeathrattle
            && candle.Zone == player.GraveyardZone && player.HandZone.Single().Card.Id == Wisp,
            "drawn candle summons a fresh dragon, then draws a replacement");
    }
}
