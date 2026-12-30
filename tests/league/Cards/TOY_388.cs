// 粉笔美术家（TOY_388，引擎文件 Sets/League/TOY_388.cs）的逐卡 proof：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class ChalkArtistProof
{
    private const string Id = "TOY_388";

    [GroupProof("card-TOY_388")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DrawTransformsKeepsStatsAndCost();
        DeckWithoutMinionsDrawsNothing();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 4 && card[GameTag.HEALTH] == 3
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.EPIC,
            $"Chalk Artist is a 4 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} priest epic: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Battlecry: Draw a minion. Transform it into a random Legenda"), $"its text: {text}");
    }

    // 战吼抽一张随从并当场变形：牌库里全是小精灵（1/1、0 费），抽到的那张变成随机传说随从，
    // 保留小精灵的印刷攻血（1/1）和费用（0）；牌库恰好少一张。
    private static void DrawTransformsKeepsStatsAndCost()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        Check(player.DeckZone.All(c => c.Card.Id == MechanicProof.Wisp), "the deck holds only wisps");
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var legendary = player.HandZone.OfType<Minion>().FirstOrDefault(m => m.Card.Rarity == Rarity.LEGENDARY);
        Check(legendary != null && player.HandZone.Count == 1,
            $"the battlecry drew a minion and returned it as a legendary minion: hand has {player.HandZone.Count} card(s)");
        Check(legendary.AttackDamage == 1 && legendary.Health == 1 && legendary.Cost == 0,
            $"the legendary keeps the wisp's 1/1 and 0 cost: {legendary.AttackDamage}/{legendary.Health}, {legendary.Cost} mana, {legendary.Card.Id}");
        Check(player.DeckZone.Count == 29, $"the deck paid one card: {player.DeckZone.Count} left");
    }

    // 牌库里没有随从就只空过：抽不到牌，手里不添牌，牌库不缩。
    private static void DeckWithoutMinionsDrawsNothing()
    {
        var game = MechanicProof.NewGame(
            Enumerable.Repeat(Cards.FromId("GAME_005"), 30),   // 硬币：牌库 30 张全是法术
            Enumerable.Repeat(Cards.FromId(MechanicProof.Wisp), 30));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        int before = player.DeckZone.Count;
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.HandZone.Count == 0 && player.DeckZone.Count == before,
            $"a deck without minions draws nothing: hand {player.HandZone.Count}, deck {player.DeckZone.Count}");
    }

    // 冒烟：美术家加十四张经典牌（正好 15 个 ID），贪心对镜子 8 局，局局打完、美术家有打出。
    private static void Smoke()
    {
        var run = MechanicProof.Smoke("chalk-artist", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Chalk Artist was played in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
