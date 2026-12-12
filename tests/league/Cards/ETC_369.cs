using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 清冷音韵（ETC_369，引擎文件 Sets/League/ETC_369.cs）：3 费萨满法术。
// 「恢复#8点生命值。压轴：召唤一个3/3并具有嘲讽的元素。」压轴本身的规则在 FinaleProof。
internal static class ETC_369Proof
{
    private const string Id = "ETC_369";
    private const string Elemental = "ETC_369t";

    [GroupProof("card-ETC_369")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Elemental);
        Card card = Cards.FromId(Id);
        Check(card.Cost == 3 && card.Type == CardType.SPELL && card.Class == CardClass.SHAMAN, $"3 mana Shaman spell: {card.Cost} mana, {card.Type}, {card.Class}");
        Card elemental = Cards.FromId(Elemental);
        Check(elemental.Cost == 3 && elemental[GameTag.ATK] == 3 && elemental[GameTag.HEALTH] == 3 && elemental[GameTag.TAUNT] == 1
            && elemental[GameTag.CARDRACE] == 18 && !elemental.Collectible,
            $"Chill Elemental is an uncollectible 3/3 Elemental with Taunt: {elemental.Cost} mana, {elemental[GameTag.ATK]}/{elemental[GameTag.HEALTH]}, taunt {elemental[GameTag.TAUNT]}");
        RestoreAndSummon();
    }

    // 恢复 8 点不超过上限；花光法力打出，压轴召唤清冷元素。
    private static void RestoreAndSummon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        var ogre = LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        MechanicProof.Damage(game, ogre, 5);                               // 6/7 少了 5
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.Health == 7 && ogre.Damage == 0, $"restores 8 to the target, capped at full: {ogre.Health}/{ogre.BaseHealth}");
        var elemental = player.BoardZone.Single(m => m.Card.Id == Elemental);
        Check(elemental.AttackDamage == 3 && elemental.BaseHealth == 3 && elemental[GameTag.TAUNT] == 1 && player.RemainingMana == 0,
            $"spent every mana, so the 3/3 Taunt Elemental is summoned: {elemental.AttackDamage}/{elemental.BaseHealth}, mana left {player.RemainingMana}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
