// 随从身上的卡面亡语与附魔亡语共用宿主，分别从主动触发和死亡队列入队。
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class GrantedDeathrattleProof
{
    private const string Baron = "FP1_031";      // 瑞文戴尔男爵
    private const string Egg = "FP1_007";        // 蛛魔之卵
    private const string Nerubian = "FP1_007t";  // 蛛魔
    private const string Ghoul = "FP1_024";      // 蹒跚的食尸鬼
    private const string Libram = "BT_025";      // 智慧圣契

    [GroupProof("death-granted")]
    internal static void Run()
    {
        CheckBothPaths(silenced: false);
        CheckSecondaryDeath();
        CheckBothPaths(silenced: true);
        CheckBothPaths(silenced: true, mixed: true);
        CheckSilenceAfterGrant();
    }

    private static void Grant(Minion host)
    {
        var player = host.Controller;
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Libram);
        MechanicProof.Play(player, MechanicProof.InHand(player, Libram), host);
        Proof.Check(host.HasDeathrattle && player.HandZone.Count == 0, "libram grants a deathrattle");
    }

    // 沉默后新授予的亡语仍可翻倍。随从重新带有亡语标记，不能据此恢复卡面文字。
    private static void CheckBothPaths(bool silenced, bool mixed = false)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var baron = LeagueCardsProof.Summon(player, Baron);
        var egg = LeagueCardsProof.Summon(player, Egg);
        if (silenced) egg.Silence();
        Grant(egg);
        Proof.Check(egg.IsSilenced == silenced, "grant preserves the host's silence state");

        new ActivateDeathrattleTask(EntityType.TARGET).Process(game, player, baron, egg);
        game.ProcessTasks();
        game.DeathProcessingAndAuraUpdate();
        Proof.Check(egg.Zone == player.BoardZone, "explicit activation leaves the recipient alive");
        CheckResult(2, "activation");

        // 地标与随从同批离场时，死亡创建改走 ResolveMixedBoardDeaths。
        BoardObject location = null;
        if (mixed)
        {
            location = (BoardObject)Entity.FromCard(player, Cards.FromId("VAC_522")); // 潮汐之池
            player.BoardZone.Add(location);
            location.ToBeDestroyed = true;
        }
        MechanicProof.Damage(game, egg, egg.Health);
        if (mixed) Proof.Check(location.Zone == player.GraveyardZone, "location retired in the same batch");
        Proof.Check(egg.Zone == player.GraveyardZone, "recipient died");
        CheckResult(4, "death");

        void CheckResult(int count, string phase)
        {
            Proof.Check(MechanicProof.Hand(player).SequenceEqual(Enumerable.Repeat(Libram, count)),
                $"{phase}: granted deathrattle should double, silenced={silenced}");
            int tokens = player.BoardZone.Count(m => m.Card.Id == Nerubian);
            Proof.Check(tokens == (silenced ? 0 : count),
                $"{phase}: printed deathrattle, silenced={silenced}, tokens={tokens}");
        }
    }

    // 交换沉默和授予的先后，卡面亡语和已有的附魔亡语都应失效。
    private static void CheckSilenceAfterGrant()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Baron);
        var egg = LeagueCardsProof.Summon(player, Egg);
        Grant(egg);
        egg.Silence();
        MechanicProof.Damage(game, egg, egg.Health);
        Proof.Check(egg.Zone == player.GraveyardZone && player.HandZone.Count == 0
            && player.BoardZone.All(m => m.Card.Id != Nerubian),
            "silence after grant removes both deathrattles even with the multiplier");
    }

    // 两次全场伤害刚好击杀被强化的野猪，下一轮死亡创建应只处理一次宿主。
    private static void CheckSecondaryDeath()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Baron);
        var boar = LeagueCardsProof.Summon(player, MechanicProof.Boar);
        Grant(boar);
        var ghoul = LeagueCardsProof.Summon(player, Ghoul);
        MechanicProof.Damage(game, ghoul, ghoul.Health);
        Proof.Check(boar.Zone == player.GraveyardZone, "second damage wave kills the recipient");
        Proof.Check(MechanicProof.Hand(player).SequenceEqual(new[] { Libram, Libram }),
            "secondary death resolves the granted deathrattle twice");
    }
}
