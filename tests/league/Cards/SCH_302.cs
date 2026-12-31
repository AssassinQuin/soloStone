// 流光之赐的复制紧邻友方目标，不能挤到已有随从的右侧。
using System.Linq;
using static MechanicProof;

internal static class GiftOfLuminanceProof
{
    [GroupProof("card-SCH_302")]
    internal static void Run()
    {
        const string gift = "SCH_302";
        var player = NewGame().Player1;
        var original = LeagueCardsProof.Summon(player, Ogre);
        var neighbor = LeagueCardsProof.Summon(player, Raptor);
        SetHand(player, gift);
        Mana(player, 10);
        Play(player, InHand(player, gift), original);
        var board = player.BoardZone.ToArray();
        Check(board.Length == 3 && board[0] == original && board[2] == neighbor
            && board[1].Card.Id == Ogre && board[1].AttackDamage == 1 && board[1].Health == 1
            && original.HasDivineShield && board[1].HasDivineShield,
            "the shielded 1/1 copy enters immediately to the right of the original");
    }
}
