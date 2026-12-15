using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 厨师曲奇（DED_522，引擎文件 Sets/League/DED_522.cs）：3 费 2/3 萨满鱼人，「吸血，亡语：装备一把2/3并具有吸血的搅汤棒。」
// 断言跟着这组：卡表数值、亡语装备搅汤棒（2 攻 3 耐久的吸血武器）、曲奇自己打人的吸血、搅汤棒经英雄攻击的吸血、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DED_522Proof
{
    private const string Id = "DED_522";
    private const string Rod = "DED_522t";

    [GroupProof("card-DED_522")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Rod);
        Numbers();
        DeathrattleEquipsTheRod();
        CookieLifestealHeals();
        RodLifestealHeals();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.SHAMAN && card.IsRace(Race.MURLOC)
            && card[GameTag.LIFESTEAL] == 1 && card[GameTag.DEATHRATTLE] == 1,
            $"Cookie the Cook is a 3 mana 2/3 Shaman Murloc with Lifesteal and a Deathrattle: {card.Cost} mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var rod = Cards.FromId(Rod);
        Check(rod.Type == CardType.WEAPON && rod.Cost == 3 && rod[GameTag.ATK] == 2 && rod[GameTag.HEALTH] == 3 && rod[GameTag.LIFESTEAL] == 1,
            $"Cookie's Stirring Rod is a 3 mana 2/3 weapon with Lifesteal: {rod.Cost} mana, {rod[GameTag.ATK]}/{rod[GameTag.HEALTH]}");
    }

    private static void DeathrattleEquipsTheRod()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Weapon == null, "no weapon before the Deathrattle");
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        var rod = player.Hero.Weapon;
        Check(rod != null && rod.Card.Id == Rod, $"the Deathrattle equipped Cookie's Stirring Rod: {rod?.Card.Id ?? "none"}");
        Check(rod.AttackDamage == 2 && rod.Durability == 3, $"the rod is a 2/3 weapon: {rod.AttackDamage}/{rod.Durability}");
    }

    private static void CookieLifestealHeals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var cookie = LeagueCardsProof.Summon(player, Id);
        LeagueCardsProof.Summon(opponent, MechanicProof.Wisp);
        player.Hero.Damage = 5;
        Check(cookie.AttackDamage == 2 && cookie.Health == 3, "Cookie the Cook is on the board as a 2/3");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(game.Process(MinionAttackTask.Any(player, cookie, opponent.BoardZone[0])), "Cookie the Cook attacks the enemy Wisp");
        Check(player.Hero.Damage == 3, $"Lifesteal healed the hero for 2: 5 -> {player.Hero.Damage}");
    }

    private static void RodLifestealHeals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 3);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 3);
        var rod = player.Hero.Weapon;
        Check(rod != null && rod.Card.Id == Rod, "the rod is equipped");
        LeagueCardsProof.Summon(opponent, MechanicProof.Boar);
        player.Hero.Damage = 5;
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(opponent);
        Check(game.Process(HeroAttackTask.Any(player, opponent.BoardZone[0])), "the hero attacks with the rod");
        // 引擎的战斗结算里防守方照常反击（野猪 1 点，死了也打）：5 + 1 - 2（吸血）= 4。
        Check(player.Hero.Damage == 4, $"the rod's Lifesteal healed 2 of the 1 retaliation damage: 5 -> {player.Hero.Damage}");
        Check(rod.Durability == 2, $"the rod lost one durability: {rod.Durability}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("cookie-the-cook", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Cookie the Cook was played in the smoke games");
        Console.WriteLine("  Cookie the Cook was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
