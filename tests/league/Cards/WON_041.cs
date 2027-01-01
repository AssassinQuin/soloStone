// 时空跃迁者克罗米：历史时期分支。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static MechanicProof;

// 时空跃迁者克罗米（WON_041）的战吼直接施放选中的历史时期，其余三张各洗入一次。
internal static class WON_041Proof
{
    [GroupProof("card-WON_041", "audit-missing")]
    internal static void Run()
    {
        const string id = "WON_041";
        const string chosen = "WON_041t2";
        string[] epochs = { "WON_041t", chosen, "WON_041t3", "WON_041t4" };
        Registered(id);
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, id);
        var chromie = InHand(player, id);
        Mana(player, 10);
        int deckCount = player.DeckZone.Count;
        Play(player, chromie);
        var offered = player.Choice.Choices.Select(entityId => game.IdEntityDic[entityId].Card.Id);
        Check(offered.SequenceEqual(epochs), "the battlecry offers the four historical epochs");
        Answer(game, player, card => card.Card.Id == chosen);
        Check(((Minion)chromie).AttackDamage == 6 && ((Minion)chromie).Health == 6 && player.HandZone.IsEmpty,
            "the selected epoch resolves immediately without entering hand");
        Check(player.DeckZone.Count == deckCount + 3
            && player.DeckZone.Where(p => epochs.Contains(p.Card.Id)).Select(p => p.Card.Id)
                .OrderBy(cardId => cardId, StringComparer.Ordinal).SequenceEqual(epochs.Where(cardId => cardId != chosen)),
            "only the three unselected epochs are shuffled into the deck");
    }

    internal static void DrawEpoch(Controller player, string id)
    {
        var epoch = Entity.FromCard(player, Cards.FromId(id));
        int deckCount = player.DeckZone.Count;
        player.DeckZone.Add(epoch);
        Generic.Draw(player, epoch);
        Check(epoch.Zone == player.GraveyardZone && player.DeckZone.Count == deckCount - 1
            && player.HandZone.Any(card => card.Card.Id == Wisp),
            "a drawn epoch is cast and replaced by a draw");
    }
}
