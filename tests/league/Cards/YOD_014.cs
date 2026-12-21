using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 永世掠夺者（YOD_014，引擎文件 Sets/League/YOD_014.cs）：6 费 4/4 的牧师普通龙随从，
// 「战吼：对一个随从造成等同于其攻击力的伤害。」一组断言：卡表数值、按目标攻击力造成伤害、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class YOD_014Proof
{
    private const string Id = "YOD_014";

    [GroupProof("card-YOD_014")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DealsTheTargetsAttackAsDamage();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.COMMON && card.IsRace(Race.DRAGON) && card[GameTag.BATTLECRY] == 1,
            $"Eternal Predator is a 6 mana 4/4 Priest common Dragon with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void DealsTheTargetsAttackAsDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        var ogre = LeagueCardsProof.Summon(enemy, MechanicProof.Ogre); // 6/7
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 6);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), ogre);
        Check(ogre.Health == 1 && ogre.Damage == 6,
            $"the 6-attack Ogre took 6 damage: health {ogre.Health}, damage {ogre.Damage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("eternal-predator", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Eternal Predator was played in the smoke games");
        System.Console.WriteLine("  Eternal Predator was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
