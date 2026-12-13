using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 魔导师晨拥（AV_200，引擎文件 Sets/League/AV_200.cs）：7 费 30 血 5 甲的法师传说英雄牌，「战吼：再次施放你在
// 本局对战中施放过的每个法术派系的一个法术。」，英雄技能是奥术爆裂（AV_200p2）。荣誉击杀的机制场景在
// HonorableKillProof，这里一张牌一组断言：卡表数值、英雄牌打出后的样子（战吼的两个学派各重放一个）、
// 没施放过的学派不重放、重放必须有目标（只能打随从的法术在空场落空）、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class MagisterDawngraspProof
{
    private const string Id = "AV_200", Burst = "AV_200p2";
    private const string Frostbolt = "CS2_024", Fireball = "CS2_029", Cone = "EX1_275";
    private const string Taunt = MechanicProof.Taunt;   // 4 费 3/5 嘲讽

    [GroupProof("card-AV_200")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Burst);
        Numbers();
        TwoSchoolsRecastOneEach();
        UncastSchoolDoesNotRecast();
        TheRecastMustHaveATarget();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.HERO && card.Cost == 7 && card[GameTag.HEALTH] == 30 && card[GameTag.ARMOR] == 5
            && card.Class == CardClass.MAGE && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Magister Dawngrasp is a 7 mana Mage legend hero card with 30 Health and 5 Armor: {card.Cost} mana, {card[GameTag.HEALTH]}, {card[GameTag.ARMOR]}");
        Check(Cards.GetHeroPower(card[GameTag.HERO_POWER]).Id == Burst, "his Hero Power tag names Arcane Burst");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Recast a spell from each spell school you've cast this game."), $"his text: {text}");
        var burst = Cards.FromId(Burst);
        Check(burst.Type == CardType.HERO_POWER && burst.Cost == 2 && burst[(GameTag)1920] == 1
            && MagisterDawngrasp.BurstDamage == 2 && MagisterDawngrasp.HonorableKillGain == 2,
            $"Arcane Burst is a 2 mana Hero Power with Honorable Kill: {burst.Cost}, HK {burst[(GameTag)1920]}, damage {MagisterDawngrasp.BurstDamage}, gain +{MagisterDawngrasp.HonorableKillGain}");
        string burstText = System.Text.RegularExpressions.Regex.Replace(burst.Text.Replace("$", "").Replace("<b>", "").Replace("</b>", ""), @"\s+", " ");
        Check(burstText.Contains("Deal 2 damage.") && burstText.Contains("Honorable Kill: Gain +2 damage."), $"its text: {burstText}");
        // 这张 proof 施放的两个法术是两个学派（数值从卡表行读）：火球术学派 2、寒冰箭学派 3。
        Check(Cards.FromId(Fireball)[GameTag.SPELL_SCHOOL] == 2 && Cards.FromId(Frostbolt)[GameTag.SPELL_SCHOOL] == 3,
            $"Fireball is school 2 (Fire) and Frostbolt school 3 (Frost) in the card table");
    }

    // 施放过火和冰霜两个学派：战吼各重放一个（火球 6 + 寒冰箭 3 = 对方英雄 9 点），重放本身不进施放记录。
    private static void TwoSchoolsRecastOneEach()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var minion = LeagueCardsProof.Summon(game.Player2, Taunt);
        MechanicProof.SetHand(player, Id, Frostbolt, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Frostbolt), minion);   // 3 点，随从剩 2
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), minion);    // 6 点，随从死了
        Check(game.Player2.BoardZone.IsEmpty, "the setup leaves the enemy board empty");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Card.Id == Id && player.Hero.Health == 30 && player.Hero.Damage == 0 && player.Hero.Armor == 5,
            $"Dawngrasp is the hero: {player.Hero.Health} Health, {player.Hero.Armor} Armor");
        Check(player.Hero.HeroPower.Card.Id == Burst, "Arcane Burst is his Hero Power");
        Check(game.Player2.Hero.Damage == 9,
            $"one spell of each school is recast at the enemy hero: Frostbolt 3 + Fireball 6 = {game.Player2.Hero.Damage}");
        Check(player.HandZone.Count == 0, "the recasts happened in the battlecry, the hand stays as it was");
    }

    // 只施放过一个学派：战吼只重放一个（火球 6 点），没施放过的冰霜不重放。
    private static void UncastSchoolDoesNotRecast()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var minion = LeagueCardsProof.Summon(game.Player2, Taunt);
        MechanicProof.SetHand(player, Id, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), minion);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(game.Player2.Hero.Damage == 6,
            $"only the Fire school recasts: Fireball 6, no Frostbolt on top = {game.Player2.Hero.Damage}");
    }

    // 重放必须有目标：只能指定随从的冰锥术（学派 3，卡面 1 点）在敌方场上没有随从时，改打自己场上唯一的随从，
    // 不打英雄；两边都没有随从时落空，对局照常。
    private static void TheRecastMustHaveATarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var mine = LeagueCardsProof.Summon(player, Taunt);
        MechanicProof.SetHand(player, Id, Cone);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Cone), mine);   // 冰锥术打自己的随从，1 点
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(mine[GameTag.FROZEN] == 1 && mine.Damage == 2,
            $"Cone of Cold has no enemy minion to target, so it is recast on my minion: frozen {mine[GameTag.FROZEN]}, damage {mine.Damage}");
        Check(game.Player2.Hero.Damage == 0, "the enemy hero is not a target of the recast: Cone of Cold cannot hit a hero");

        game = MechanicProof.NewGame();
        player = game.Player1;
        mine = LeagueCardsProof.Summon(player, Taunt);
        MechanicProof.SetHand(player, Id, Cone, Fireball);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Cone), mine);
        mine.Destroy();
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(game.Player2.Hero.Damage == 0, "with no minion on either board the recast of Cone of Cold fizzles");
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Fireball), game.Player2.Hero);
        Check(game.Player2.Hero.Damage == 6, "the game goes on after the fizzled recast: Fireball 6");
    }

    private static void Smoke()
    {
        int used = 0;
        var run = MechanicProof.Smoke("dawngrasp", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) =>
        {
            if (task.PlayerTaskType == PlayerTaskType.HERO_POWER && game.CurrentPlayer.Hero.HeroPower.Card.Id == Burst)
                used++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Magister Dawngrasp was played in the smoke games");
        Console.WriteLine($"  Magister Dawngrasp was played {run.Played.GetValueOrDefault(Id)} times; Arcane Burst was used {used} times in the smoke games");
        Check(used > 0, "the greedy policy used Arcane Burst in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
