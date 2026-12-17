using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 魔鬼交易（RLK_211，引擎文件 Sets/League/RLK_211.cs）：5 费恶魔猎手法术，
// 「召唤两个3/3并具有吸血的邪能邪犬。如果你的牌库中没有随从牌，再召唤两个。」
// 断言跟着这组：卡表数值、召唤两只 3/3 吸血恶魔邪犬、牌库无随从牌再召两只、满场能召几只召几只、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class RLK_211Proof
{
    private const string Id = "RLK_211";
    private const string Felfiend = "RLK_211t";

    [GroupProof("card-RLK_211")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Felfiend);
        Numbers();
        SummonsTwoFelfiends();
        EmptyDeckSummonsFour();
        FullBoardSummonsAsManyAsFit();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 5 && card.Class == CardClass.DEMONHUNTER,
            $"Deal with a Devil is a 5 mana Demon Hunter spell: {card.Cost} mana");
        var token = Cards.FromId(Felfiend);
        Check(token.Type == CardType.MINION && token.Cost == 3 && token[GameTag.ATK] == 3 && token[GameTag.HEALTH] == 3
            && token.IsRace(Race.DEMON) && token[GameTag.LIFESTEAL] == 1,
            $"Felfiend is a 3 mana 3/3 Demon with Lifesteal: {token.Cost} mana {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    private static void SummonsTwoFelfiends()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var fiends = player.BoardZone.Where(m => m.Card.Id == Felfiend).ToList();
        Check(fiends.Count == 2, $"two Felfiends were summoned: {player.BoardZone.Count(m => m.Card.Id == Felfiend)}");
        Check(fiends.All(m => m.AttackDamage == 3 && m.Health == 3 && m.IsRace(Race.DEMON) && m.HasLifeSteal),
            "both Felfiends are 3/3 Lifesteal Demons");
    }

    private static void EmptyDeckSummonsFour()
    {
        // 牌库全是火球（法术）：「如果你的牌库中没有随从牌」成立，再召唤两只。
        var deck = Enumerable.Repeat(Cards.FromId("CS2_029"), 30).ToList();
        var game = MechanicProof.NewGame(deck, deck);
        var player = game.Player1;
        Check(!player.DeckZone.Any(p => p.Card.Type == CardType.MINION), "the deck holds no minions");
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count(m => m.Card.Id == Felfiend) == 4,
            $"four Felfiends were summoned with an empty-of-minions deck: {player.BoardZone.Count(m => m.Card.Id == Felfiend)}");
    }

    private static void FullBoardSummonsAsManyAsFit()
    {
        // 牌库全是火球，场上已有 6 只小精灵：第一对只能召 1 只，第二对一只也召不了。
        var deck = Enumerable.Repeat(Cards.FromId("CS2_029"), 30).ToList();
        var game = MechanicProof.NewGame(deck, deck);
        var player = game.Player1;
        for (int i = 0; i < 6; i++)
            LeagueCardsProof.Summon(player, MechanicProof.Wisp);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 7, $"the board stopped at seven: {player.BoardZone.Count}");
        Check(player.BoardZone.Count(m => m.Card.Id == Felfiend) == 1,
            $"only one more Felfiend fit: {player.BoardZone.Count(m => m.Card.Id == Felfiend)}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("deal-with-a-devil", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Deal with a Devil was played in the smoke games");
        Console.WriteLine("  Deal with a Devil was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
