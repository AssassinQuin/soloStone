using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 清理污染（YOG_502，引擎文件 Sets/League/YOG_502.cs）：4 费战士法术；熔锻版 YOG_502t。
// 「造成等同于你的护甲值的伤害，由所有随从分摊。熔锻：先获得3点护甲值。」熔锻本身的规则在 ForgeProof。
internal static class YOG_502Proof
{
    private const string Id = "YOG_502";
    private const string Forged = "YOG_502t";

    [GroupProof("card-YOG_502")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Forged);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 4 && card.Type == CardType.SPELL && card.Class == CardClass.WARRIOR && card.ForgeTarget == Forged,
            $"4 mana Warrior spell that forges into YOG_502t: {card.Cost} mana, {card.Type}, {card.Class}, forge {card.ForgeTarget}");
        Check(Cards.FromId(Forged).Cost == 4 && Cards.FromId(Forged).Type == CardType.SPELL && Cards.FromId(Forged).ForgeTarget == null,
            "the Forged version is a 4 mana spell with no further Forge");
        Damage(0, false, 0, 0);
        Damage(4, false, 4, 4);
        Damage(2, true, 5, 5);
    }

    // 两边各一个随从：每个随从各受「护甲值」那么多伤害，英雄不受；熔锻版先得 3 点护甲再算。
    private static void Damage(int armor, bool forged, int expectedDamage, int expectedArmor)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var mine = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        var theirs = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        MechanicProof.SetHand(player, forged ? Forged : Id);
        MechanicProof.Armor(player, armor);
        string played = forged ? Forged : Id;
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, played));
        Check(mine.Damage == expectedDamage && theirs.Damage == expectedDamage,
            $"{played} with {armor} Armor: every minion takes {expectedDamage}: {mine.Damage} and {theirs.Damage}");
        Check(player.Hero.Armor == expectedArmor && player.Hero.Health == 30 && enemy.Hero.Health == 30 && enemy.Hero.Armor == 0,
            $"heroes are not hit and the Armor stays at {expectedArmor}: {player.Hero.Armor}, heroes {player.Hero.Health}/{enemy.Hero.Health}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
