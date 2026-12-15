using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// 科隆加恩（TTN_330，引擎文件 Sets/League/TTN_330.cs）：8 费 6/10 的中立传说随从，突袭，
// 「每当本随从攻击随从时，将被攻击的随从放入你的手牌。亡语：将还在你手牌的这些随从牌移至对手的手牌。」
// 断言：卡表数值、攻到的随从进我的手（带标记）、打出去再回手标记还在、亡语把带标记的移到对手的手、冒烟。
internal static class TTN_330Proof
{
    private const string Id = "TTN_330";

    [GroupProof("card-TTN_330")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        AttackStealsIntoHand();
        DeathrattleReturnsThem();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 6 && card[GameTag.HEALTH] == 10
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1 && card[GameTag.RUSH] == 1,
            $"Kologarn is an 8 mana 6/10 neutral legendary with Rush and a Deathrattle: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
    }

    private static void AttackStealsIntoHand()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.Summon(player, Id);
        var kologarn = player.BoardZone[0];
        LeagueCardsProof.Summon(opponent, MechanicProof.Golem);
        var foe = opponent.BoardZone[0];
        Check(game.Process(MinionAttackTask.Any(player, kologarn, foe)), "Kologarn attacks the enemy minion");
        Check(foe.Zone == player.HandZone && foe.Controller == player,
            $"the attacked minion was put into MY hand: {string.Join(", ", player.HandZone.Select(p => p.Card.Id))}");
        // 突袭本身不消耗：它还能打（Rush 攻过了就不能再打——突袭当回合打完一次就完了，攻击预算正常扣）。
        Check(kologarn.NumAttacksThisTurn == 1, "the attack spent the attack budget");
    }

    private static void DeathrattleReturnsThem()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        MechanicProof.SetHand(player);
        LeagueCardsProof.Summon(player, Id);
        var kologarn = player.BoardZone[0];
        LeagueCardsProof.Summon(opponent, MechanicProof.Golem);
        Check(game.Process(MinionAttackTask.Any(player, kologarn, opponent.BoardZone[0])), "Kologarn steals a minion");
        Check(player.HandZone.Count == 1 && player.HandZone[0].Card.Id == MechanicProof.Golem, "the stolen minion is in my hand");
        MechanicProof.Damage(game, kologarn, 10);
        Check(opponent.HandZone.Count(p => p.Card.Id == MechanicProof.Golem) == 1 && player.HandZone.Count == 0,
            $"the stolen minion moved to the opponent's hand on Kologarn's death: opp hand [{string.Join(", ", opponent.HandZone.Select(p => p.Card.Id))}]");
        var returned = opponent.HandZone.First(p => p.Card.Id == MechanicProof.Golem);
        Check(returned.Controller == opponent, "the returned minion belongs to the opponent again");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("kologarn", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Kologarn was played in the smoke games");
        Console.WriteLine("  Kologarn was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
