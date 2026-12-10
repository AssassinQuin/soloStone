using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
// Sky Raider（DRG_024）的行为（M3 第一批任务 1）：战吼把一张随机海盗随从加进手牌。
// 登记在 Sets/DRG/DragonsCards.cs。检查信息用英文。
internal static class LeagueSkyRaiderProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("sky-raider")]
    internal static void Run()
    {
        Stats();
        AddsAPirate();
        Console.WriteLine("PASS sky raider: the battlecry adds a collectible Pirate minion to hand, hand size unchanged");
    }

    // 卡面数值与卡表一致（1 费 1/2）。
    private static void Stats()
    {
        var card = Cards.FromId("DRG_024");
        Check(card != null, "DRG_024 exists in the registry");
        Check(card.Cost == 1 && card.ATK == 1 && card.Health == 2, "Sky Raider is a 1-cost 1/2");
        Check(card.Implemented, "Sky Raider is implemented");
    }

    // 打出 Sky Raider：手牌里出现一张打出前不存在的实体，是可收集的海盗随从；打出耗一张、入手一张，张数不变。
    private static void AddsAPirate()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_024");
        var player = game.Player1;
        var before = player.HandZone.Select(c => c.Id).ToHashSet();
        LeagueCardsProof.Play(game, "DRG_024");
        var fresh = player.HandZone.Where(c => !before.Contains(c.Id)).ToList();
        Check(fresh.Count == 1, "one new card entity enters hand");
        var added = fresh.FirstOrDefault();
        Check(added != null && added.Card.Type == CardType.MINION && added.Card.IsRace(Race.PIRATE),
            "the added card is a Pirate minion");
        Check(added != null && added.Card.Collectible, "the added card is collectible");
        Check(player.HandZone.Count == before.Count, "hand size is unchanged (played one, gained one)");
    }
}
