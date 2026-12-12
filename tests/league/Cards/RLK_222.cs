using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 阿斯塔洛·血誓（RLK_222，引擎文件 Sets/League/RLK_222.cs）：2 费 2/2；护卫阿斯塔洛（RLK_222t1）5 费 5/5；
// 火焰使者阿斯塔洛（RLK_222t2）8 费 8/8。法力渴求本身的规则（水晶怎么数、目标什么时候有）在 ManathirstProof。
internal static class RLK_222Proof
{
    private const string Bloodsworn = "RLK_222";
    private const string Protector = "RLK_222t1";
    private const string Flamebringer = "RLK_222t2";

    [GroupProof("card-RLK_222")]
    internal static void Run()
    {
        MechanicProof.Registered(Bloodsworn, Protector, Flamebringer);
        Stats(Bloodsworn, 2, 2, 2);
        Stats(Protector, 5, 5, 5);
        Stats(Flamebringer, 8, 8, 8);
        AtTenCrystals();
    }

    private static void Stats(string id, int cost, int attack, int health)
    {
        var card = Cards.FromId(id);
        Check(card.Cost == cost && card[GameTag.ATK] == attack && card[GameTag.HEALTH] == health && card[GameTag.BATTLECRY] == 1,
            $"{id} is a {cost}-cost {attack}/{health} minion with a Battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, type {card.Type}");
    }

    // 三段都在渴求满足时打出去：2 点伤害、加护卫；5 点护甲、加火焰使者；14 点伤害随机分给所有敌人。
    private static void AtTenCrystals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Bloodsworn);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Bloodsworn), enemy.Hero);
        Check(enemy.Hero.Health == 28 && MechanicProof.Hand(player).SequenceEqual(new[] { Protector }),
            $"Bloodsworn: 2 damage and the Protector in hand: enemy hero {enemy.Hero.Health}, hand {string.Join(",", MechanicProof.Hand(player))}");
        MechanicProof.Play(player, MechanicProof.InHand(player, Protector));
        Check(player.Hero.Armor == 5 && MechanicProof.Hand(player).SequenceEqual(new[] { Flamebringer }),
            $"Protector: 5 Armor and the Flamebringer in hand: armor {player.Hero.Armor}, hand {string.Join(",", MechanicProof.Hand(player))}");
        for (int i = 0; i < 2; i++) LeagueCardsProof.Summon(enemy, MechanicProof.Ogre);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Flamebringer));
        int lost = (28 - enemy.Hero.Health) + enemy.BoardZone.Sum(m => m.Damage) + 7 * (2 - enemy.BoardZone.Count);
        Check(lost == 14, $"Flamebringer at 10 crystals: Manathirst (10) makes it 14 damage in all: {lost}");
        Check(player.BoardZone.Select(m => m.Card.Id).OrderBy(x => x, System.StringComparer.Ordinal)
            .SequenceEqual(new[] { Flamebringer, Protector, Bloodsworn }.OrderBy(x => x, System.StringComparer.Ordinal)), "the three Astalors are in play");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
