using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 石英碎击槌（DEEP_016，引擎文件 Sets/League/DEEP_016.cs）：4 费 3/3 死亡骑士武器，「吸血。冻结任何受到你的英雄伤害的角色。」
// 断言跟着这组：卡表数值、英雄打随从冻结并吸血回 3、随从打随从不冻结、英雄打英雄冻结敌英雄、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DEEP_016Proof
{
    private const string Id = "DEEP_016";

    [GroupProof("card-DEEP_016")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        HeroAttackFreezesMinionAndHeals();
        MinionAttackDoesNotFreeze();
        HeroAttackFreezesHero();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Collectible && card.Cost == 4 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.DEATHKNIGHT && card[GameTag.LIFESTEAL] == 1 && card[GameTag.FREEZE] == 1,
            $"Quartzite Crusher is a 4 mana 3/3 Death Knight weapon with Lifesteal and Freeze: {card.Cost} mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void Equip(Game game, Controller player)
    {
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id == Id && weapon.AttackDamage == 3 && weapon.Durability == 3,
            $"the crusher is equipped as a 3/3 weapon: {weapon?.AttackDamage}/{weapon?.Durability}");
    }

    private static void HeroAttackFreezesMinionAndHeals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        Equip(game, player);
        var foe = LeagueCardsProof.Summon(opponent, MechanicProof.Taunt);
        player.Hero.Damage = 6;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(game.Process(HeroAttackTask.Any(player, foe)), "the hero attacks the enemy minion");
        Check(foe.Health == 2, $"the minion took 3 damage: 5 -> {foe.Health}");
        Check(foe[GameTag.FROZEN] == 1, "the minion damaged by the hero is frozen");
        // 嘲讽随从活下来反击 3 点，吸血回 3 点，净伤害 0：6 + 3 - 3 = 6。
        Check(player.Hero.Damage == 6, $"Lifesteal healed the 3 damage back (retaliation 3): 6 -> {player.Hero.Damage}");
        Check(player.Hero.Weapon.Durability == 2, $"the weapon lost one durability: {player.Hero.Weapon.Durability}");
    }

    private static void MinionAttackDoesNotFreeze()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        Equip(game, player);
        var raptor = LeagueCardsProof.Summon(player, MechanicProof.Raptor);
        var foe = LeagueCardsProof.Summon(opponent, MechanicProof.Taunt);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(game.Process(MinionAttackTask.Any(player, raptor, foe)), "the Raptor attacks the enemy minion");
        Check(foe[GameTag.FROZEN] == 0, "a minion damaged by a minion is not frozen by the weapon");
    }

    private static void HeroAttackFreezesHero()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        Equip(game, player);
        player.Hero.Damage = 6;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(game.Process(HeroAttackTask.Any(player, opponent.Hero)), "the hero attacks the enemy hero");
        Check(opponent.Hero[GameTag.FROZEN] == 1, "the enemy hero damaged by the hero is frozen");
        Check(player.Hero.Damage == 3, $"Lifesteal healed our hero for 3: 6 -> {player.Hero.Damage}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("quartzite-crusher", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Quartzite Crusher was played in the smoke games");
        Console.WriteLine("  Quartzite Crusher was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
