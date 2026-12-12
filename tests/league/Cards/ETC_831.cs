using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 刺鬃乐师（ETC_831，引擎文件 Sets/League/ETC_831.cs）：1 费 1/3 野猪人。
// 「压轴：你召唤的下一只野兽获得+1/+1。」压轴本身的规则在 FinaleProof（随从打出时也判、只加一次、不是野兽的不消耗）。
internal static class ETC_831Proof
{
    private const string Id = "ETC_831";
    private const string Muse = "ETC_831e";

    [GroupProof("card-ETC_831")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Muse);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 1 && card[GameTag.ATK] == 1 && card[GameTag.HEALTH] == 3 && card[GameTag.CARDRACE] == 43,
            $"1 mana 1/3 Quilboar: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
        Card muse = Cards.FromId(Muse);
        Check(muse.Type == CardType.ENCHANTMENT && !muse.Collectible, $"Thornmantle's Muse is an uncollectible enchantment: {muse.Type}");
        NextBeast(true);
        NextBeast(false);
    }

    // 花光法力打出来，召唤的下一只野兽获得+1/+1；留着法力打出来什么都不装。
    private static void NextBeast(bool finale)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, finale ? 1 : 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var musician = player.BoardZone.Single(m => m.Card.Id == Id);
        Check(musician.AttackDamage == 1 && musician.BaseHealth == 3, $"the Musician is in play as 1/3: {musician.AttackDamage}/{musician.BaseHealth}");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Raptor));
        var raptor = player.BoardZone.Single(m => m.Card.Id == MechanicProof.Raptor);
        Check(raptor.AttackDamage == (finale ? 4 : 3) && raptor.BaseHealth == (finale ? 3 : 2),
            $"{(finale ? "spent every mana: the next Beast is 4/3" : "mana left: the next Beast is 3/2")}: {raptor.AttackDamage}/{raptor.BaseHealth}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
