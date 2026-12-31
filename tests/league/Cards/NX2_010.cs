using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;

// 死亡甲虫（NX2_010，引擎文件 Sets/League/NX2_010.cs）：6 费 6/6 亡灵的德鲁伊随从，嘲讽，
// 「法力渴求（11）：获得+4/+4和冲锋。」
// 断言：卡表数值与嘲讽标签（含附魔 NX2_010e 的登记）、10 个水晶打出只是 6/6 且不能攻击、
// 11 个水晶打出是 10/10 并当回合就能打脸（冲锋生效）、冒烟。
internal static class NX2_010Proof
{
    private const string Id = "NX2_010";

    [GroupProof("card-NX2_010")]
    internal static void Run()
    {
        Registered();
        Numbers();
        TenCrystalsIsAPlainBody();
        ElevenCrystalsGrantsBuffAndCharge();
        Smoke();
    }

    private static void Registered() => MechanicProof.Registered(Id, "NX2_010e");

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 6 && card[GameTag.ATK] == 6
            && card[GameTag.HEALTH] == 6 && card.Class == CardClass.DRUID && card.IsRace(Race.UNDEAD)
            && card[GameTag.TAUNT] == 1,
            $"Death Beetle is a 6 mana 6/6 Druid Undead with Taunt: {card.Cost}, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void TenCrystalsIsAPlainBody()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        var beetle = player.BoardZone[0];
        Check(beetle.AttackDamage == 6 && beetle.Health == 6,
            $"10 crystals keep it a 6/6: {beetle.AttackDamage}/{beetle.Health}");
        Check(!player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == beetle.Id),
            "without the Manathirst there is no Charge, the Beetle is exhausted");
    }

    private static void ElevenCrystalsGrantsBuffAndCharge()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 11);
        Check(player.BaseMana == 11, "the player holds 11 permanent mana crystals");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        game.DeathProcessingAndAuraUpdate();
        var beetle = player.BoardZone[0];
        Check(beetle.AttackDamage == 10 && beetle.Health == 10,
            $"Manathirst (11) grants +4/+4: {beetle.AttackDamage}/{beetle.Health}");
        Check(beetle.HasCharge, "the enchantment granted Charge");
        int healthBefore = opponent.Hero.Health;
        var attack = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == beetle.Id && t.Target?.Id == opponent.Hero.Id);
        Check(attack != null && game.Process(attack), "the Charged Beetle can attack the hero on the entry turn");
        game.DeathProcessingAndAuraUpdate();
        Check(opponent.Hero.Health == healthBefore - 10, $"the attack dealt 10 damage: {opponent.Hero.Health - healthBefore}");
        var copy = (Minion)Generic.Copy(player, beetle, beetle, Zone.PLAY);
        game.DeathProcessingAndAuraUpdate();
        Check(copy.HasCharge && copy.NumAttacksThisTurn == 0 && beetle.NumAttacksThisTurn == 1,
            "the copy keeps granted Charge but has its own attack count");
        var second = player.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source == copy && t.Target == opponent.Hero);
        Check(second != null && game.Process(second) && opponent.Hero.Health == healthBefore - 20,
            "the copied Beetle can attack the hero on entry");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("death-beetle", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Console.WriteLine("  Death Beetle was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
