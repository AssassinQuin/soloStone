using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 滑冰元素（TOY_375，引擎文件 Sets/League/TOY_375.cs）：5 费 3/4 元素；微型版 TOY_375t 1 费 1/1。
// 「微型化。战吼：冻结一个敌方随从。获得等同于其攻击力的护甲值。」微型化本身的规则在 MiniaturizeProof。
internal static class TOY_375Proof
{
    private const string Id = "TOY_375";
    private const string Mini = "TOY_375t";
    private const string Senjin = "CS2_179";     // 4 费 3/5 嘲讽

    [GroupProof("card-TOY_375")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Mini);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 5 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4 && card[GameTag.CARDRACE] == 18 && card[GameTag.BATTLECRY] == 1
            && card.OnPlayAdds?.SequenceEqual(new[] { Mini }) == true,
            $"5 mana 3/4 Elemental with a Battlecry that adds TOY_375t: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var mini = Cards.FromId(Mini);
        Check(mini.Cost == 1 && mini[GameTag.ATK] == 1 && mini[GameTag.HEALTH] == 1 && mini[GameTag.BATTLECRY] == 1 && mini.OnPlayAdds == null,
            $"the Mini is a 1 mana 1/1 with the same Battlecry and no Miniaturize: {mini.Cost} mana, {mini[GameTag.ATK]}/{mini[GameTag.HEALTH]}");
        FreezeAndArmor(Id);
        FreezeAndArmor(Mini);
    }

    // 冻结目标，护甲值等于它结算时的攻击力；两张都是。
    private static void FreezeAndArmor(string played)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var target = LeagueCardsProof.Summon(game.Player2, Senjin);
        MechanicProof.SetHand(player, played);
        MechanicProof.Mana(player, Cards.FromId(played).Cost);
        MechanicProof.Play(player, MechanicProof.InHand(player, played), target);
        var skater = player.BoardZone.Single(m => m.Card.Id == played);
        Check(skater.AttackDamage == Cards.FromId(played)[GameTag.ATK] && skater.BaseHealth == Cards.FromId(played)[GameTag.HEALTH]
            && player.RemainingMana == 0, $"{played} is in play at its printed stats: {skater.AttackDamage}/{skater.BaseHealth}");
        Check(target.IsFrozen && target.Damage == 0 && player.Hero.Armor == 3,
            $"{played}: freezes the enemy minion and gains Armor equal to its Attack: frozen {target.IsFrozen}, armor {player.Hero.Armor}");
        Check(played == Id ? MechanicProof.Hand(player).SequenceEqual(new[] { Mini }) : MechanicProof.Hand(player).Length == 0,
            played == Id ? "the Mini is in hand" : "the Mini adds nothing");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
