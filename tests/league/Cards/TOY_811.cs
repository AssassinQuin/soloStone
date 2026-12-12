using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 绒绒虎（TOY_811，引擎文件 Sets/League/TOY_811.cs）：3 费 3/2 野兽；微型版 TOY_811t 1 费 1/1。
// 「微型化。突袭，吸血，圣盾。」微型化本身的规则在 MiniaturizeProof。
internal static class TOY_811Proof
{
    private const string Id = "TOY_811";
    private const string Mini = "TOY_811t";

    [GroupProof("card-TOY_811")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Mini);
        Stats(Id, 3, 3, 2, true);
        Stats(Mini, 1, 1, 1, false);
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var tigress = player.BoardZone.Single();
        Check(tigress[GameTag.RUSH] == 1 && tigress[GameTag.LIFESTEAL] == 1 && tigress[GameTag.DIVINE_SHIELD] == 1,
            $"in play it has Rush, Lifesteal and Divine Shield: rush {tigress[GameTag.RUSH]}, lifesteal {tigress[GameTag.LIFESTEAL]}, shield {tigress[GameTag.DIVINE_SHIELD]}");
        Check(MechanicProof.Hand(player).SequenceEqual(new[] { Mini }), "the Mini is in hand");
    }

    private static void Stats(string id, int cost, int attack, int health, bool addsMini)
    {
        var card = Cards.FromId(id);
        Check(card.Cost == cost && card[GameTag.ATK] == attack && card[GameTag.HEALTH] == health && card[GameTag.CARDRACE] == 20
            && card[GameTag.RUSH] == 1 && card[GameTag.LIFESTEAL] == 1 && card[GameTag.DIVINE_SHIELD] == 1
            && (addsMini ? card.OnPlayAdds?.SequenceEqual(new[] { Mini }) == true : card.OnPlayAdds == null),
            $"{id} is a {cost} mana {attack}/{health} Beast with Rush, Lifesteal and Divine Shield{(addsMini ? " and Miniaturize" : "")}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
