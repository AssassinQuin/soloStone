using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 维伦，流亡者领袖（GDB_131，引擎文件 Sets/League/GDB_131.cs）：7 费 7/7 的中立传说德莱尼随从，嘲讽，
// 「亡语：触发你在本局对战中使用过的所有其他德莱尼的战吼和亡语。」断言：卡表数值和德莱尼、
// 本局用过的德莱尼的战吼被重新触发（火焰杂耍者 AT_094，2 费德莱尼，战吼对随机敌人打 1——
// 对面没有随从时一定打英雄，可断言）、维伦自己不算（场上只有它时亡语不重触发任何东西）、冒烟。
internal static class GDB_131Proof
{
    private const string Id = "GDB_131";
    private const string Juggler = "AT_094";

    [GroupProof("card-GDB_131")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        ReplaysPlayedDraenei();
        ExcludesItself();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 7 && card[GameTag.ATK] == 7 && card[GameTag.HEALTH] == 7
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.TAUNT] == 1 && card.IsRace(Race.DRAENEI),
            $"Velen, Leader of the Exiled is a 7 mana 7/7 neutral legendary Draenei with Taunt and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(Cards.FromId(Juggler).IsRace(Race.DRAENEI) && Cards.FromId(Juggler).Cost == 2,
            "Flame Juggler (AT_094) is a 2-cost Draenei with a Battlecry");
    }

    private static void ReplaysPlayedDraenei()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        // 对面场上不放随从：火焰杂耍者的战吼一定打到英雄（1 点）。
        MechanicProof.SetHand(player, Juggler);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 2);
        MechanicProof.Play(player, MechanicProof.InHand(player, Juggler));
        int heroAfterJuggler = opponent.Hero.Health;
        Check(heroAfterJuggler == 30 - 1, $"the Juggler's own battlecry hit the enemy hero once: {heroAfterJuggler}");
        LeagueCardsProof.Summon(player, Id);
        var velen = player.BoardZone.First(m => m.Card.Id == Id);
        var plays = game.HistoryFacts.Query.Plays().Where(f => f.ControllerId == player.Id).ToList();
        var draenei = plays.Select(f => f.Definition?.Materialize()).Where(c => c != null && c.Type == CardType.MINION && c.IsRace(Race.DRAENEI)).ToList();
        MechanicProof.Damage(game, velen, 7);
        Check(opponent.Hero.Health == heroAfterJuggler - 1,
            $"Velen's deathrattle replayed the Juggler's battlecry: {heroAfterJuggler} -> {opponent.Hero.Health}");
    }

    private static void ExcludesItself()
    {
        // 只有维伦自己（它是德莱尼，但不算「其他德莱尼」）：亡语不重触发任何东西——对面英雄满血不动。
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        int heroBefore = opponent.Hero.Health;
        MechanicProof.Damage(game, player.BoardZone[0], 7);
        Check(opponent.Hero.Health == heroBefore, $"no other Draenei was played, the enemy hero untouched: {opponent.Hero.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("velen-leader-of-the-exiled", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Velen was played in the smoke games");
        Console.WriteLine("  Velen was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
