// 安纳塞隆。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

// 安纳塞隆（SW_092）：验证手牌达到或离开上限时的费用与可出牌动作。
internal static class SW_092Proof
{
    private const string Id = "SW_092";

    [GroupProof("card-SW_092", "audit-missing")]
    internal static void Run()
    {
        var player = NewGame().Player1;
        SetHand(player, new[] { Id }.Concat(Enumerable.Repeat(Wisp, 8)).ToArray());
        var card = InHand(player, Id);
        Mana(player, 1);
        // 直接布置手牌或改上限不经过 Game.Process，需先结算光环使缓存费用失效。
        player.Game.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 6 && Find(player, PlayerTaskType.PLAY_CARD, card) == null,
            "Anetheron costs 6 and cannot be played with 1 mana one card below the hand limit");

        Generic.AddHandPhase(player, Entity.FromCard(player, Cards.FromId(Wisp)));
        player.Game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Count == 10 && player.HandZone.IsFull, "the tenth card fills the hand");
        Check(card.Cost == 1, $"Anetheron costs 1 in a full hand, got {card.Cost}");
        Check(Find(player, PlayerTaskType.PLAY_CARD, card) != null,
            "Anetheron counts itself in a full hand and becomes playable for 1 mana");

        Play(player, player.HandZone.Last());
        Check(card.Cost == 6 && Find(player, PlayerTaskType.PLAY_CARD, card) == null,
            "Anetheron returns to 6 as soon as another card leaves the full hand");

        player[GameTag.MAXHANDSIZE] = 9;
        player.Game.DeathProcessingAndAuraUpdate();
        Check(card.Cost == 1, "Anetheron checks the current hand limit");
        Play(player, card);
        Check(player.UsedMana == 1 && player.BoardZone.Any(m => m.Id == card.Id),
            "playing Anetheron from a full hand charges 1 before it leaves the hand");
        Registered(Id);
    }
}
