using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
// 暗天（DRG_204）的行为（M3 第一批任务 7）：对随机随从打 1，按手牌张数重复（法强有效）。
// 登记在 Sets/DRG/DragonsCards.cs。重复伤害照复仇之怒的 DamageRandomTargets，次数动态所以用 CustomTask 循环。
internal static class LeagueDarkSkiesProof
{
    private static void Check(bool value, string message) => Proof.Check(value, message);

    [GroupProof("dark-skies")]
    internal static void Run()
    {
        Stats();
        RepeatsPerCardInHand();
        ZeroWithAnEmptyHand();
        Console.WriteLine("PASS dark skies: it deals one damage to random minions once per card in hand, and zero"
            + " times with an empty hand");
    }

    // 卡面数值与卡表一致（3 费术士法术）。
    private static void Stats()
    {
        var card = Cards.FromId("DRG_204");
        Check(card.Cost == 3 && card.Type == CardType.SPELL, "Dark Skies is a 3-cost spell");
        Check(card.Implemented, "Dark Skies is implemented");
    }

    private static int BoardHealth(Controller player) =>
        player.BoardZone.Sum(m => m.Health);

    // 手里还有 2 张时结算：场上随从总共掉 2 血，两边英雄血量不动。
    private static void RepeatsPerCardInHand()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_204");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DRG_204", "SW_075", "SW_075");
        player.BaseMana = 10;
        for (int i = 0; i < 2; i++)
        {
            LeagueCardsProof.Summon(player, "SW_075");
            LeagueCardsProof.Summon(game.Player2, "SW_075");
        }
        int boardHealth = BoardHealth(player) + BoardHealth(game.Player2);
        int myHero = player.Hero.Health;
        int theirHero = game.Player2.Hero.Health;
        LeagueCardsProof.Play(game, "DRG_204");
        Check(player.HandZone.Count == 2, "two cards stayed in hand");
        Check(BoardHealth(player) + BoardHealth(game.Player2) == boardHealth - 2,
            "two random minion hits dealt 2 damage in total");
        Check(player.Hero.Health == myHero && game.Player2.Hero.Health == theirHero,
            "heroes took no damage");
    }

    // 打出后手牌为空：一次也不打。
    private static void ZeroWithAnEmptyHand()
    {
        var game = LeagueCardsProof.NewGame(false, "DRG_204");
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, "DRG_204");
        player.BaseMana = 10;
        LeagueCardsProof.Summon(player, "SW_075");
        LeagueCardsProof.Summon(game.Player2, "SW_075");
        int boardHealth = BoardHealth(player) + BoardHealth(game.Player2);
        LeagueCardsProof.Play(game, "DRG_204");
        Check(player.HandZone.Count == 0, "the hand is empty after playing");
        Check(BoardHealth(player) + BoardHealth(game.Player2) == boardHealth,
            "no damage is dealt with an empty hand");
    }
}
