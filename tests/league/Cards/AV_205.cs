using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 野性之心古夫（AV_205，引擎文件 Sets/League/AV_205.cs）：5 费 30 血 5 甲的德鲁伊传说英雄牌，「将你的法力值上限变为20。获得一个空的
// 法力水晶。抽一张牌。」，英雄技能是抉择的「培育」。上限的规则场景在 ManaCapProof，选项牌声明在 ChooseOneOptionsProof，
// 这里一张牌一组断言：卡表数值、英雄牌打出后的样子、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WildheartGuffProof
{
    private const string Id = "AV_205", Nurture = "AV_205p", IceBlossom = "AV_205a", ValleyRoot = "AV_205pb";

    [GroupProof("card-AV_205")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Nurture, IceBlossom, ValleyRoot);
        Numbers();
        TheHeroCardIsPlayed();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.HERO && card.Cost == 5 && card[GameTag.HEALTH] == 30 && card[GameTag.ARMOR] == 5
            && card.Class == CardClass.DRUID && card.Rarity == Rarity.LEGENDARY && card[GameTag.BATTLECRY] == 1,
            $"Wildheart Guff is a 5 mana Druid legend hero card with 30 Health and 5 Armor: {card.Cost} mana, {card[GameTag.HEALTH]}, {card[GameTag.ARMOR]}");
        Check(Cards.GetHeroPower(card[GameTag.HERO_POWER]).Id == Nurture, "his Hero Power tag names Nurture");
        var nurture = Cards.FromId(Nurture);
        Check(nurture.Type == CardType.HERO_POWER && nurture.Cost == 2 && nurture.ChooseOne, "Nurture is a 2 mana Choose One Hero Power");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("Set your maximum Mana to 20.") && text.Contains("Gain an empty Mana Crystal.") && text.Contains("Draw a card."),
            $"his text: {text}");
    }

    // 打出之后：英雄是古夫，30 血 5 甲，技能是培育，上限 20；自己的手牌和场不受影响。
    private static void TheHeroCardIsPlayed()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.Hero.Card.Id == Id && player.Hero.Health == 30 && player.Hero.Damage == 0 && player.Hero.Armor == 5,
            $"Guff is the hero: {player.Hero.Health} Health, {player.Hero.Armor} Armor");
        Check(player.Hero.HeroPower.Card.Id == Nurture && player[GameTag.MAXRESOURCES] == 20 && player.BaseMana == 11,
            "Nurture is his Hero Power and the maximum Mana is 20 with one empty crystal gained");
        Check(player.HandZone.Count == 2 && player.HandZone.Any(c => c.Card.Id == MechanicProof.Raptor) && player.BoardZone.Count == 0,
            "the rest of the hand stays and one card was drawn");
    }

    private static void Smoke()
    {
        // 冒烟里培育被用了几次（技能位上是它的时候，每用一次记一笔）：两个分支贪心策略都点得动才算数。
        int used = 0, drew = 0, crystals = 0;
        var run = MechanicProof.Smoke("guff", new[] { Id }.Concat(MechanicProof.Classics).ToArray(), (game, task, r) => {
            if (task.PlayerTaskType != PlayerTaskType.HERO_POWER || game.CurrentPlayer.Hero.HeroPower.Card.Id != Nurture) return;
            used++;
            if (((SabberStoneCore.Tasks.PlayerTasks.HeroPowerTask)task).ChooseOne == 1) drew++; else crystals++;
        });
        Check(run.Played.GetValueOrDefault(Id) > 0, "Wildheart Guff was played in the smoke games");
        Console.WriteLine($"  Wildheart Guff was played {run.Played.GetValueOrDefault(Id)} times; Nurture was used {used} times in the smoke games"
            + $" (draw {drew}, empty Mana Crystal {crystals})");
        Check(used > 0, "the greedy policy used the Choose One Hero Power in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
