using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 盗墓匪贼（WON_340，引擎文件 Sets/League/WON_340.cs）：4 费 6/4 的盗贼普通亡灵随从，
// 「亡语：获取一张幸运币。」
// 一张牌一组断言：卡表数值、死掉时手里多一张真正的幸运币（GAME_005）、满手牌时币在路上烧掉、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class WON_340Proof
{
    private const string Id = "WON_340";
    private const string Coin = MechanicProof.Coin;   // GAME_005

    [GroupProof("card-WON_340")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        DeathGivesACoin();
        FullHandBurnsTheCoin();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 4 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 4
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.COMMON
            && card[GameTag.CARDRACE] == (int)Race.UNDEAD && card[GameTag.DEATHRATTLE] == 1,
            $"Tomb Pillager is a 4 mana 6/4 Rogue common Undead with a Deathrattle: {card.Cost} mana, "
            + $"{card[GameTag.ATK]}/{card[GameTag.HEALTH]}, class {card.Class}, rarity {card.Rarity}, race {card[GameTag.CARDRACE]}");
    }

    // 死掉：手里多一张幸运币（引擎自带的 GAME_005）。
    private static void DeathGivesACoin()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Wisp);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(!player.HandZone.Any(c => c.Card.Id == Coin), "no coin in hand before the death");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        var coins = player.HandZone.Where(c => c.Card.Id == Coin).ToList();
        Check(coins.Count == 1, $"the Deathrattle granted exactly one Coin: hand [{string.Join(", ", MechanicProof.Hand(player))}]");
        Check(coins[0].Cost == 0, "the Coin is the 0-cost GAME_005");
    }

    // 满手牌时死掉：币按手牌上限路径烧掉，手牌不变。
    private static void FullHandBurnsTheCoin()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, new[] { Id }.Concat(Enumerable.Repeat(MechanicProof.Wisp, 9)).ToArray());
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        LeagueCardsProof.SetHand(game, player, Enumerable.Repeat(MechanicProof.Wisp, 10).ToArray());
        Check(player.HandZone.Count == 10 && player.HandZone.All(c => c.Card.Id == MechanicProof.Wisp),
            "the hand was refilled to ten Wisps");
        MechanicProof.Damage(game, player.BoardZone[0], 4);
        Check(player.HandZone.Count == 10 && player.HandZone.All(c => c.Card.Id == MechanicProof.Wisp),
            "the full hand stays full without the Coin");
        Check(player.GraveyardZone.Count(c => c.Card.Id == Coin) == 1,
            $"the Coin was burnt on its way in: {player.GraveyardZone.Count(c => c.Card.Id == Coin)} Coin in the graveyard");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("tomb-pillager-wonders", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Tomb Pillager was played in the smoke games");
        Console.WriteLine("  Tomb Pillager was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
