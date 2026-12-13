using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 洛欧塞布（CORE_FP1_030，核心系列的重印，引擎文件 Sets/League/CORE_FP1_030.cs）：5 费 5/5 中立传说。
// 「战吼：下个回合敌方法术的法力值消耗增加（5）点。」
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CORE_FP1_030Proof
{
    private const string Id = "CORE_FP1_030", Fireball = "CS2_029";

    [GroupProof("card-CORE_FP1_030")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        var card = Cards.FromId(Id);
        Check(card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5 && card.Type == CardType.MINION
            && card[GameTag.BATTLECRY] == 1 && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY,
            "Loatheb (Core) is a 5 mana 5/5 neutral legend with a Battlecry");
        Check(card.Identity.Equals(Cards.FromId("FP1_030").Identity),
            "the Core reprint is one card with Loatheb (FP1_030) for every rule that compares cards");
        Check(Cards.FromId(Fireball).Type == CardType.SPELL && Cards.FromId(Fireball).Cost == 4, "Fireball is a 4 mana spell");

        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(foe, Fireball);
        game.DeathProcessingAndAuraUpdate();
        var fireball = MechanicProof.InHand(foe, Fireball);
        Check(fireball.Cost == 4, "Fireball costs 4 before");
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(fireball.Cost == 9, $"on the opponent's next turn their spells cost 5 more: Fireball at {fireball.Cost}");
        MechanicProof.EndTurn(player);
        Check(fireball.Cost == 9 && !MechanicProof.Finds(foe, SabberStoneCore.Tasks.PlayerTasks.PlayerTaskType.PLAY_CARD, fireball).Any(),
            $"in that turn Fireball is at {fireball.Cost} and cannot be paid for with {foe.RemainingMana} mana");
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);
        Check(fireball.Cost == 4, $"after that turn the increase is gone: Fireball at {fireball.Cost}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
