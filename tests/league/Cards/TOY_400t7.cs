using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 埃辛诺斯战刃（TOY_400t7，引擎文件 Sets/League/TOY_400t7.cs）：5 费 3/4 武器，初版印刷，
// 「After attacking a minion, your hero may attack again.」。
// 一张牌一组断言：卡表数值（初版 4 点耐久，现代 3）、装上 3/4、打随从后英雄还能再打
// （这一下可以打脸）、打英雄不触发再打（第二次攻击被拒）、冒烟。
// 近似（武器这刀正好磨没时的额外攻击，引擎文件类注释）：不设断言。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TOY_400t7Proof
{
    private const string Id = "TOY_400t7";

    [GroupProof("card-TOY_400t7")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        MinionAttackGrantsAnotherAttack();
        HeroAttackGrantsNothing();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.WEAPON && card.Cost == 5 && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.EPIC && !card.Collectible
            && card[GameTag.ATK] == 3 && card[GameTag.DURABILITY] == 4,
            $"Warglaives of Azzinoth (first edition) is a 5 mana 3/4 weapon: "
            + $"{card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.DURABILITY]}");
    }

    // 打随从（1/1 的小猪被打死，武器磨掉 1 耐久）之后英雄可以再打一下（打脸）；两下共磨 2 耐久。
    private static void MinionAttackGrantsAnotherAttack()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var boar = LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var weapon = player.Hero.Weapon;
        Check(weapon != null && weapon.AttackDamage == 3 && weapon.Durability == 4,
            $"the 3/4 weapon is equipped: {weapon?.AttackDamage}/{weapon?.Durability}");
        Check(game.Process(HeroAttackTask.Any(player, boar)), "the hero attacks the Boar");
        Check(boar.Zone.Type == Zone.GRAVEYARD, "the 1/1 Boar died to the attack");
        Check(weapon.Durability == 3, $"one durability is spent: {weapon.Durability}");
        Check(player.Hero.CanAttack, "the hero may attack again after attacking a minion");
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the extra attack goes face");
        Check(foe.Hero.Health == 27, $"the extra attack dealt 3: {foe.Hero.Health} health");
        Check(weapon.Durability == 2, $"two attacks wear two durability: {weapon.Durability}");
    }

    // 打的是英雄就不触发：第二下攻击被拒。
    private static void HeroAttackGrantsNothing()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks the enemy hero");
        Check(!player.Hero.CanAttack, "no extra attack was granted");
        Check(!game.Process(HeroAttackTask.Any(player, foe.Hero)), "a second attack is refused");
        Check(player.Hero.Health == 30, "nothing else happened");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("warglaives-azzinoth-fe", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Warglaives of Azzinoth was played in the smoke games");
        Console.WriteLine("  Warglaives of Azzinoth was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
