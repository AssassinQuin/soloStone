using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 艾萨拉的哨兵（TSC_919，引擎文件 Sets/League/TSC_919.cs）：5 费 5/6 的中立普通随从，嘲讽，
// 「亡语：将一张沉没的哨兵置于你的牌库底。」断言：卡表数值、衍生牌的三个关键字（圣盾/嘲讽/吸血）、
// 沉没的哨兵落在牌库底（其他牌上面）、冒烟。
internal static class TSC_919Proof
{
    private const string Id = "TSC_919";
    private const string Token = "TSC_919t";

    [GroupProof("card-TSC_919")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Token);
        Numbers();
        TokenGoesToTheBottom();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 5 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 6
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.COMMON && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.TAUNT] == 1,
            $"Azsharan Sentinel is a 5 mana 5/6 neutral common with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        var token = Cards.FromId(Token);
        Check(token.Type == CardType.MINION && !token.Collectible && token.Cost == 5
            && token[GameTag.ATK] == 5 && token[GameTag.HEALTH] == 6 && token[GameTag.TAUNT] == 1
            && token[GameTag.DIVINE_SHIELD] == 1 && token[GameTag.LIFESTEAL] == 1,
            $"Sunken Sentinel is a 5 mana 5/6 with Divine Shield, Taunt and Lifesteal: {token[GameTag.ATK]}/{token[GameTag.HEALTH]}");
    }

    private static void TokenGoesToTheBottom()
    {
        // 牌库里留一张野猪；亡语之后牌库底是沉没的哨兵（野猪在它上面，先被抽走）。
        var game = MechanicProof.NewGame(MechanicProof.Deck(MechanicProof.Boar), MechanicProof.Deck(MechanicProof.Wisp));
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(!player.DeckZone.Any(c => c.Card.Id == Token), $"the token is not in the deck before the death ({player.DeckZone.Count} cards)");
        MechanicProof.Mana(player, 5);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.Damage(game, player.BoardZone[0], 6);
        Check(player.DeckZone.Count > 0 && player.DeckZone.First().Card.Id == Token,
            $"the Sunken Sentinel sits at the bottom (the last card to be drawn): bottom={player.DeckZone.First().Card.Id}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("azsharan-sentinel", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Azsharan Sentinel was played in the smoke games");
        Console.WriteLine("  Azsharan Sentinel was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
