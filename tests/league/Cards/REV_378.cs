using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets.League;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 涂粉取证师（REV_378，引擎文件 Sets/League/REV_378.cs）：3 费 3/4 的中立普通随从，「战吼：下个回合你的
// 对手随从牌的法力值消耗增加（1）点。」一组断言：卡表数值、税挂上后对手手里的随从牌加 1 费而法术和我自己的
// 牌不动、对手的下个回合税还在并按 3 费打出苦囚、对手回合结束税撤掉、战吼之后才进对手手牌的随从牌也加 1 费、
// 冒烟。
// 税附魔 REV_378e 的行已进 tokens.txt 并在 LeagueCards 登记（2026-12-20），REV_378e 断言随行通过。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ForensicDusterProof
{
    private const string Id = "REV_378", Tax = "REV_378e";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2
    private const string Taunt = MechanicProof.Taunt;     // 4 费 3/5 嘲讽
    private const string Frostbolt = "CS2_024";

    [GroupProof("card-REV_378")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        TheTaxHitsMinionsOnly();
        TheTaxCoversTheNextTurnAndExpires();
        MinionsDrawnAfterTheBattlecryAreTaxedToo();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 3 && card[GameTag.ATK] == 3 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.BATTLECRY] == 1,
            $"Forensic Duster is a 3 mana 3/4 neutral common with a battlecry: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(card.Text.Replace("[x]", ""), @"\s+", " ");
        Check(text.Contains("opponent's minions cost (1) more next turn"), $"its text: {text}");
        var tax = Cards.FromId(Tax);
        Check(tax.Type == CardType.ENCHANTMENT && tax.Implemented,
            $"Dusting (the tax enchantment) is an enchantment with behaviour: {tax.Type}");
        string taxText = System.Text.RegularExpressions.Regex.Replace(tax.Text, @"\s+", " ");
        Check(taxText.Contains("minions cost (1) more"), $"its text: {taxText}");
    }

    // 税挂上后：对手手里的随从牌 +1 费，法术不加，我自己的手牌不加。
    private static void TheTaxHitsMinionsOnly()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        MechanicProof.SetHand(foe, Raptor, Frostbolt);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(MechanicProof.InHand(foe, Raptor).Cost == 3, $"the foe's Raptor costs 3 while the tax is on: {MechanicProof.InHand(foe, Raptor).Cost}");
        Check(MechanicProof.InHand(foe, Frostbolt).Cost == 2, $"the foe's Frostbolt stays 2: {MechanicProof.InHand(foe, Frostbolt).Cost}");
        Check(MechanicProof.InHand(player, MechanicProof.Wisp).Cost == 0, "my own hand is not taxed");
    }

    // 对手的下个回合税还在（按 3 费打出苦囚），对手回合结束税撤掉（新进手牌回到原价）。
    private static void TheTaxCoversTheNextTurnAndExpires()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.SetHand(foe, Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.Mana(foe, 10);
        Check(MechanicProof.InHand(foe, Raptor).Cost == 3, "on the foe's next turn the Raptor still costs 3");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Raptor));
        Check(foe.RemainingMana == 7, $"the taxed Raptor really cost 3 of the 10 crystals: {foe.RemainingMana} left");
        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(foe, Taunt);
        Check(MechanicProof.InHand(foe, Taunt).Cost == 4,
            $"after the foe's turn the tax is gone: Taunt costs {MechanicProof.InHand(foe, Taunt).Cost}, not 5");
    }

    // 战吼之后才进对手手牌的随从牌同样加 1 费（光环跟着手牌区走）。
    private static void MinionsDrawnAfterTheBattlecryAreTaxedToo()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.SetHand(foe, MechanicProof.Ogre);
        // 区变动只把 Add 指令入队，结算在下一次 AuraUpdate（真实对局由任务边界的 DeathProcessingAndAuraUpdate 冲）。
        // SetHand 在任务流之外，这里显式过一次冲刷点，等于真实抽牌后的下一个阶段边界。
        game.AuraUpdate();
        Check(MechanicProof.InHand(foe, MechanicProof.Ogre).Cost == 7,
            $"an Ogre entering the foe's hand after the battlecry is taxed too: {MechanicProof.InHand(foe, MechanicProof.Ogre).Cost}, not 6");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("forensic-duster", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Forensic Duster was played in the smoke games");
        Console.WriteLine($"  Forensic Duster was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
