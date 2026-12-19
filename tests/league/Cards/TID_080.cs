using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 墨晕伏击者（TID_080，引擎文件 Sets/League/TID_080.cs）：2 费 1/2 的盗贼普通纳迦随从，潜行，
// 「攻击时具有+3攻击力和免疫。」
// 一张牌一组断言：卡表数值（2 费 1/2、纳迦、盗贼、稀有；卡面带潜行和攻击时免疫的标签）、场上带潜行、
// 攻击时攻击力 +3（嘲讽随从正好掉 4 点）、攻击中免疫（嘲讽的反击不掉血）、攻击结束回到 1 点攻击力、
// 下一刀还是 +3（配对没有叠起来）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TID_080Proof
{
    private const string Id = "TID_080";
    private const string Taunt = MechanicProof.Taunt;    // CS2_179 Sen'jin Shieldmasta，4 费 3/5 嘲讽
    private const string Taunt2 = "CS2_179";

    [GroupProof("card-TID_080")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        WhileAttacking();
        SecondAttackKeepsThePairing();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 2 && card[GameTag.ATK] == 1
            && card[GameTag.HEALTH] == 2 && card.Class == CardClass.ROGUE && card.Rarity == Rarity.RARE
            && card.IsRace(Race.NAGA) && card[GameTag.STEALTH] == 1
            && card[GameTag.IMMUNE_WHILE_ATTACKING] == 1,
            $"Inkveil Ambusher is a 2 mana 1/2 Rogue rare Naga with Stealth and Immune while attacking: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    // 潜行在场：召唤后带潜行（攻击时引擎自己解除）。
    private static void WhileAttacking()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var inkveil = LeagueCardsProof.Summon(player, Id);
        LeagueCardsProof.Summon(foe, Taunt);
        game.DeathProcessingAndAuraUpdate();
        Check(inkveil.HasStealth, "the Inkveil Ambusher is stealthed in play");
        Check(inkveil.AttackDamage == 1, "outside its attacks the attack stays 1");
        // 召唤带走一回合：过完一轮到它的回合再攻击。
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        var defender = foe.BoardZone.First(m => m.Card.Id == Taunt);
        Check(game.Process(MinionAttackTask.Any(player, inkveil, defender)), "the attack is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(defender.Health == 1,
            $"the defender took 4 (1 base + 3 while attacking): {defender.Health} health left");
        Check(inkveil.Health == 2,
            $"the attacker is Immune while attacking, the riposte deals nothing: {inkveil.Health} health left");
        Check(inkveil.AttackDamage == 1,
            $"after the attack the +3 is gone: attack {inkveil.AttackDamage}");
        Check(!inkveil.HasStealth, "attacking removed the Stealth");
    }

    // 下一刀：加成和摘除是配对的，第二刀还是正好 +3，没有叠起来。
    private static void SecondAttackKeepsThePairing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        var inkveil = LeagueCardsProof.Summon(player, Id);
        LeagueCardsProof.Summon(foe, Taunt);
        LeagueCardsProof.Summon(foe, Taunt2);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, inkveil, foe.BoardZone[0])), "the first attack is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(foe.BoardZone[0].Health == 1,
            $"the first attack deals exactly 4: {foe.BoardZone[0].Health} health left");
        Check(inkveil.AttackDamage == 1, "the attack value is back to 1 after the first attack");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, inkveil, foe.BoardZone[1])), "the second attack is accepted");
        game.DeathProcessingAndAuraUpdate();
        Check(foe.BoardZone[1].Health == 1,
            $"the second attack still deals exactly 4: {foe.BoardZone[1].Health} health left");
        Check(inkveil.AttackDamage == 1, "the attack value is back to 1 after the second attack");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("inkveil-ambusher", new[] { Id, Taunt }.Concat(MechanicProof.Classics.Take(13)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Inkveil Ambusher was played in the smoke games");
        Console.WriteLine("  Inkveil Ambusher was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
