using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 希望圣契（BT_024，引擎文件 Sets/League/BT_024.cs）：9 费圣骑士史诗法术，
// 「恢复#8点生命值。召唤一个8/8并具有嘲讽和圣盾的守卫。」
// 一张牌一组断言：卡表数值（9 费圣骑史诗神圣法术；守卫 8/8 嘲讽圣盾；圣契牌族）、治疗自己的英雄 8 点并
// 召唤守卫、目标可以是敌方英雄（治疗对方，守卫还是自己的）、9 费付掉、己方场满时治疗照走守卫不上、
// 冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LibramOfHopeProof
{
    private const string Id = "BT_024", Guardian = "BT_024t";
    private const string Ogre = MechanicProof.Ogre;

    [GroupProof("card-BT_024")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Guardian);
        Numbers();
        HealAndSummon();
        EnemyHeroIsALegalTarget();
        FullBoardStillHeals();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 9 && card.Class == CardClass.PALADIN
            && card.Rarity == Rarity.EPIC && card[GameTag.SPELL_SCHOOL] == 5
            && FamilyRules.Is(card, CardFamily.Libram),
            $"Libram of Hope is a 9 mana Paladin epic Holy Libram: {card.Cost} mana, class {card.Class}, rarity {card.Rarity}, school {card[GameTag.SPELL_SCHOOL]}");
        var guardian = Cards.FromId(Guardian);
        Check(guardian.Type == CardType.MINION && !guardian.Collectible
            && guardian[GameTag.ATK] == 8 && guardian[GameTag.HEALTH] == 8
            && guardian[GameTag.TAUNT] == 1 && guardian[GameTag.DIVINE_SHIELD] == 1,
            $"the Ancient Guardian is an 8/8 with Taunt and Divine Shield: {guardian[GameTag.ATK]}/{guardian[GameTag.HEALTH]}");
    }

    // 自己的英雄受了 10 点伤：治疗 8 点（30 血的英雄回到 28），守卫 8/8 上场，带嘲讽和圣盾；9 费付掉。
    private static void HealAndSummon()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, player.Hero, 10);
        Check(player.Hero.Health == 20, $"the hero took 10 damage: {player.Hero.Health} health");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.Hero);
        Check(player.RemainingMana == 1, $"9 Mana Crystals were paid: {player.RemainingMana} left");
        Check(player.Hero.Health == 28, $"the hero was healed by 8: {player.Hero.Health} health");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Guardian, "the Ancient Guardian is summoned");
        var guardian = player.BoardZone[0];
        Check(guardian.AttackDamage == 8 && guardian.Health == 8 && guardian.HasTaunt && guardian.HasDivineShield,
            $"the Guardian is an 8/8 with Taunt and Divine Shield: {guardian.AttackDamage}/{guardian.Health}");
    }

    // 治疗量不够的也能补满：目标可以是敌方的英雄——对方的英雄回 8 点，守卫还是自己的。
    private static void EnemyHeroIsALegalTarget()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Damage(game, foe.Hero, 6);
        Check(foe.Hero.Health == 24, $"the enemy hero took 6 damage: {foe.Hero.Health} health");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), foe.Hero);
        Check(foe.Hero.Health == 30, $"the enemy hero was healed back to full: {foe.Hero.Health} health");
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Guardian && foe.BoardZone.Count == 0,
            "the Guardian is summoned for the caster");
    }

    // 己方场满（七个随从）：治疗照走，守卫不上场，回合照过。
    private static void FullBoardStillHeals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        for (int i = 0; i < 7; i++)
            LeagueCardsProof.Summon(player, Ogre);
        Check(player.BoardZone.IsFull, "the board is full");
        MechanicProof.Damage(game, player.Hero, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.Hero);
        Check(player.Hero.Health == 28 && player.BoardZone.Count == 7
            && player.BoardZone.All(m => m.Card.Id == Ogre),
            $"the heal happened and no Guardian fits: {player.Hero.Health} health, {player.BoardZone.Count} minions");
        MechanicProof.EndTurn(player);
        Check(ReferenceEquals(game.CurrentPlayer, game.Player2), "the turn passes to player 2 afterwards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("libram-of-hope", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Libram of Hope was played in the smoke games");
        Console.WriteLine("  Libram of Hope was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
