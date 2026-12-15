using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 奥（BT_735，引擎文件 Sets/League/BT_735.cs）：5 费 7/3 的中立传说随从，野兽/元素双种族，
// 「亡语：召唤一个0/3的可以在你的下个回合复活本随从的「奥的灰烬」。」断言：卡表数值和双种族、
// 亡语召唤 0/3 的灰烬（落在它死的位置）、我的回合开始变身成奥（满 7/3）、第二次回合开始不再变、冒烟。
internal static class BT_735Proof
{
    private const string Id = "BT_735";
    private const string Token = "BT_735t";

    [GroupProof("card-BT_735")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        AshesThenResurrection();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card.IsRace(Race.BEAST) && card.IsRace(Race.ELEMENTAL),
            $"Al'ar is a 5 mana 7/3 neutral legendary Beast/Elemental with a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 1
            && token[GameTag.ATK] == 0 && token[GameTag.HEALTH] == 3,
            $"Ashes of Al'ar is a 1 mana 0/3: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    private static void AshesThenResurrection()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Token && player.BoardZone[0].Health == 3,
            $"the Ashes of Al'ar (0/3) took Al'ar's slot: {Board(player)}");
        // 我的回合结束、对面回合结束、再回到我的回合开始：变身成奥（满状态 7/3）。
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id
            && player.BoardZone[0].AttackDamage == 7 && player.BoardZone[0].Health == 3,
            $"at the start of my turn the Ashes transformed into Al'ar: {Board(player)}");
        // 再走一整圈：奥还是奥（变身是一次性的）。
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Id && player.BoardZone[0].Health == 3,
            $"still Al'ar one turn later, no second transform: {Board(player)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("alar", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Al'ar was played in the smoke games");
        Console.WriteLine("  Al'ar was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
