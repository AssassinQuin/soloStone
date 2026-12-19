using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 正义圣契（BT_011，引擎文件 Sets/League/BT_011.cs）：5 费圣骑士普通法术，
// 「装备一把1/4的武器。将所有敌方随从的生命值变为1。」
// 一张牌一组断言：卡表数值（5 费圣骑普通神圣法术；武器 1/4；圣契牌族）、装备武器、已装备的武器被换掉、
// 敌方随从生命值都变 1（满血的、受伤的）、己方随从不动、之后才上场的敌方随从不受影响、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LibramOfJusticeProof
{
    private const string Id = "BT_011", Weapon = "BT_011t", Enchant = "BT_011e";
    private const string Axe = "CS2_106";              // 战斧（经典牌），先挂上再被换掉用
    private const string Ogre = MechanicProof.Ogre, Raptor = MechanicProof.Raptor, Wisp = MechanicProof.Wisp;

    [GroupProof("card-BT_011")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Weapon, Enchant);
        Numbers();
        ItEquipsTheWeapon();
        ItReplacesAWeapon();
        EnemyMinionsAtOneHealth();
        LaterEnemyMinionsKeepTheirHealth();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 5 && card.Class == CardClass.PALADIN
            && card.Rarity == Rarity.COMMON && card[GameTag.SPELL_SCHOOL] == 5
            && FamilyRules.Is(card, CardFamily.Libram),
            $"Libram of Justice is a 5 mana Paladin common Holy Libram: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var weapon = Cards.FromId(Weapon);
        Check(weapon.Type == CardType.WEAPON && !weapon.Collectible
            && weapon[GameTag.ATK] == 1 && weapon[GameTag.HEALTH] == 4,
            $"Overdue Justice is a 1/4 weapon: {weapon[GameTag.ATK]}/{weapon[GameTag.HEALTH]}");
        var enchant = Cards.FromId(Enchant);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Text.Contains("1"),
            $"Judgment of Justice is the enchantment: {enchant.Type}, {enchant.Text}");
    }

    // 打出法术：英雄装备迟到的正义（1/4）。
    private static void ItEquipsTheWeapon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var rod = player.Hero.Weapon;
        Check(rod != null && rod.Card.Id == Weapon, $"the hero wields Overdue Justice: {rod?.Card.Id ?? "none"}");
        Check(rod.AttackDamage == 1 && rod.Durability == 4, $"it is a 1/4 weapon: {rod.AttackDamage}/{rod.Durability}");
    }

    // 英雄已经有一把武器：被换掉（一把武器在位，正义圣契装备的武器顶掉它）。
    private static void ItReplacesAWeapon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        new WeaponTask(Axe).Process(game, player, null, null);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Weapon != null && player.Hero.Weapon.Card.Id == Axe, "the hero wields the Axe first");
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var rod = player.Hero.Weapon;
        Check(rod != null && rod.Card.Id == Weapon, $"Overdue Justice replaced the Axe: {rod?.Card.Id ?? "none"}");
    }

    // 敌方随从生命值都变 1：满血的 6/7 变 6/1，受了伤的也一样回到 1 点满血；己方随从不动。
    private static void EnemyMinionsAtOneHealth()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        var raptor = LeagueCardsProof.Summon(foe, Raptor);
        var myRaptor = LeagueCardsProof.Summon(player, Raptor);
        MechanicProof.Damage(game, ogre, 3);            // 6/7 → 6/4，跟着一起变 6/1
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(ogre.Health == 1 && ogre.AttackDamage == 6, $"the damaged Ogre is 6/1: {ogre.AttackDamage}/{ogre.Health}");
        Check(raptor.Health == 1 && raptor.AttackDamage == 3, $"the healthy Raptor is 3/1: {raptor.AttackDamage}/{raptor.Health}");
        Check(myRaptor.Health == 2 && myRaptor.AttackDamage == 3,
            $"my own Raptor keeps 3/2: {myRaptor.AttackDamage}/{myRaptor.Health}");
    }

    // 之后才上场的敌方随从不受影响（范围效果结算时在场的那批才变 1）。
    private static void LaterEnemyMinionsKeepTheirHealth()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var freshOgre = LeagueCardsProof.Summon(game.Player2, Ogre);
        Check(freshOgre.Health == 7, $"a later Ogre keeps 6/7: {freshOgre.AttackDamage}/{freshOgre.Health}");
        var wisp = LeagueCardsProof.Summon(player, Wisp);
        Check(wisp != null, "the game continues after the spell");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("libram-of-justice", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Libram of Justice was played in the smoke games");
        Console.WriteLine("  Libram of Justice was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
