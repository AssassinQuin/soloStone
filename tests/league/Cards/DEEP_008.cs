using System;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// 针岩图腾（DEEP_008，引擎文件 Sets/League/DEEP_008.cs）：2 费 0/2 图腾，「在你的回合结束时，
// 获得2点护甲值并抽一张牌。」
// 一张牌一组断言：有行为、卡表数值（2 费 0/2、图腾）、自己回合结束 +2 护甲抽一张、对方回合结束不动、
// 下个自己回合结束再 +2 再抽、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class NeedlerockTotemProof
{
    private const string Id = "DEEP_008";

    [GroupProof("card-DEEP_008")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        OwnTurnEndGainsArmorAndDraws();
        OpponentTurnEndDoesNothing();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 2 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 2
            && card[GameTag.CARDRACE] == (int)Race.TOTEM && card.Class == CardClass.SHAMAN,
            $"Needlerock Totem is a 2 mana 0/2 Shaman Totem: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("At the end of your turn, gain 2 Armor and draw a card."), $"its text: {text}");
    }

    // 自己回合结束：+2 护甲、抽一张。
    private static void OwnTurnEndGainsArmorAndDraws()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        // 开局发牌加回合开始的抽牌让手里有牌：清空手牌（挪回牌库底），抽牌的断言才数得出那张。
        MechanicProof.SetHand(player);
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Armor == 0 && player.HandZone.IsEmpty, "the setup has no Armor and an empty hand");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Armor == 2, $"the totem's turn end granted 2 Armor: {player.Hero.Armor}");
        Check(player.HandZone.Count == 1, $"the totem's turn end drew a card: {player.HandZone.Count} card in hand");
        MechanicProof.EndTurn(foe);
        // 图腾的触发在对方的回合结束不该响（护甲不动）；手牌多出的那张是过了回合边界后
        // 引擎自己的新回合开始抽牌，不是图腾给的。
        Check(player.Hero.Armor == 2, "the opponent's turn end granted no Armor");
        Check(player.HandZone.Count == 2,
            $"the opponent's turn end drew nothing (the second card is the new turn's start draw): {player.HandZone.Count} cards");
        MechanicProof.EndTurn(player);
        Check(player.Hero.Armor == 4 && player.HandZone.Count == 3,
            $"the next own turn end granted and drew again: {player.Hero.Armor} Armor, {player.HandZone.Count} cards");
    }

    // 对方回合结束不动（独立开局再摆一次，只过对方的回合）。
    private static void OpponentTurnEndDoesNothing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        MechanicProof.SetHand(player);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        // 只过对方的回合：图腾不再发放（护甲停在 2）；手牌的第二张是引擎的新回合开始抽牌。
        Check(player.Hero.Armor == 2,
            $"only the owner's turn end grants Armor: {player.Hero.Armor}");
        Check(player.HandZone.Count == 2,
            $"the foe's turn end drew nothing (the second card is the turn-start draw): {player.HandZone.Count} cards");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("needlerock-totem", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Needlerock Totem was played in the smoke games");
        Console.WriteLine("  Needlerock Totem was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
