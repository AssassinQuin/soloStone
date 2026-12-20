using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 米诺陶牛头人（TTN_466，引擎文件 Sets/League/TTN_466.cs）：6 费 5/5 突袭的战士稀有随从，
// 「每当本随从造成伤害时，获得等量的护甲值。」
// 一组断言：卡表数值、突袭进场当回合的攻击给等量护甲（打死迅猛龙给 5）、还手造成的伤害也算
// （小精灵撞上来给 5）、只挨打不给护甲、对有护甲的英雄打 5 照样给 5（护甲吸收不减发放）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MinotaurenProof
{
    private const string Id = "TTN_466";

    [GroupProof("card-TTN_466")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        RushAttackGrantsArmorOnThePlayTurn();
        CounterstrikeAndTakenDamage();
        EnemyArmorDoesNotReduceTheGain();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 6 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.WARRIOR && card.Rarity == Rarity.RARE && card[GameTag.RUSH] == 1,
            $"Minotauren is a 6 mana 5/5 Warrior rare with Rush: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, rush {card[GameTag.RUSH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "\"").Replace("</b>", "\"").Replace("\n", " "), @"\s+", " ");
        // 卡表行里只有「Rush」是粗体（归一成带引号的 "Rush"），后半句没有粗体标记。
        Check(text.Contains("\"Rush\"") && text.Contains("Whenever this minion deals damage, gain that much Armor."),
            $"its text: {text}");
    }

    // 突袭进场当回合攻击：打死 3/2 迅猛龙（造成 5 点），给 5 点护甲；自己挨的 3 点反击不给护甲。
    private static void RushAttackGrantsArmorOnThePlayTurn()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        Check(game.Process(MinionAttackTask.Any(player, body, prey)), "Rush lets him attack on the play turn");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD, "the raptor died to the 5 damage hit");
        Check(player.Hero.Armor == 5, $"he gained the 5 armor he dealt: {player.Hero.Armor}");
        Check(body.Damage == 3, $"the raptor's riposte hurt him: {body.Damage} damage");
    }

    // 还手也是「本随从造成伤害」：小精灵撞上来（他挨 1，还手 5 打死小精灵）给 5 点护甲；
    // 只挨打（直接的 2 点，来源不是他）不给护甲。
    private static void CounterstrikeAndTakenDamage()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        MechanicProof.Damage(game, body, 2);
        Check(player.Hero.Armor == 0, "damage taken is not damage dealt: no armor from the 2 direct damage");
        MechanicProof.EndTurn(player);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Wisp);
        // 小精灵是对手的当回合召唤的（召唤失调）：过一轮到它的下个回合才醒，攻击才合法。
        MechanicProof.EndTurn(foe);
        MechanicProof.EndTurn(player);
        Check(game.Process(MinionAttackTask.Any(foe, prey, body)), "the wisp attacks him");
        game.DeathProcessingAndAuraUpdate();
        Check(prey.Zone.Type == Zone.GRAVEYARD, "the wisp died to his 5 damage counterstrike");
        Check(player.Hero.Armor == 5, $"the counterstrike dealt 5 damage: {player.Hero.Armor} armor");
        MechanicProof.EndTurn(foe);
    }

    // 对有护甲的英雄打 5：护甲吸收了伤害，护甲值照给 5（按打出时算）。
    private static void EnemyArmorDoesNotReduceTheGain()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var body = player.BoardZone.Single(m => m.Card.Id == Id);
        var prey = LeagueCardsProof.Summon(foe, MechanicProof.Raptor);
        Check(game.Process(MinionAttackTask.Any(player, body, prey)), "the rush attack uses the play turn");
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Armor == 5, $"after the rush attack he holds {player.Hero.Armor} armor (expected 5)");
        MechanicProof.Armor(foe, 10);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(game.Process(MinionAttackTask.Any(player, body, foe.Hero)), "he attacks the armored enemy hero");
        game.DeathProcessingAndAuraUpdate();
        Check(foe.Hero.Armor == 5 && foe.Hero.Damage == 0, $"the armor absorbed the whole hit: {foe.Hero.Armor} armor left, {foe.Hero.Damage} damage");
        Check(player.Hero.Armor == 10, $"he gained the full 5 armor he dealt: {player.Hero.Armor} (5 from the rush attack + 5 here)");
    }

    // 冒烟：他在贪心对局里打完一整局。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("minotauren", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Minotauren was played in the smoke games");
        Console.WriteLine($"  Minotauren was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
