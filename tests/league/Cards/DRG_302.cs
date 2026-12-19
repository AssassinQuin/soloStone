using System;
using System.Linq;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 墓地符文（DRG_302，引擎文件 Sets/League/DRG_302.cs，登记在 LeagueCards.cs）：4 费的牧师法术，
// 「使一个随从获得“亡语：召唤该随从的两个复制。”」
// 一张牌一组断言：有行为（本体和 DRG_302e 各一段）、卡表数值、场上没有随从就出不了牌、被点名的随从点亮亡语、
// 它死时召唤两个「新的复制」（满血、不带亡语——wiki 备注：不是带附魔的快照）、沉默后没有亡语、
// 场上只有一个空位时只召唤一个、冒烟。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DRG_302Proof
{
    private const string Id = "DRG_302";
    private const string Enchant = "DRG_302e";
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2 野兽

    [GroupProof("card-DRG_302")]
    internal static void Run()
    {
        Check(Cards.FromId(Id).Implemented && Cards.FromId(Id).Power?.PowerTask != null,
            "Grave Rune has a behaviour: it grants a Deathrattle");
        Check(Cards.FromId(Enchant).Implemented && Cards.FromId(Enchant).Power?.DeathrattleTask != null,
            "Grave Rune (DRG_302e) carries the granted Deathrattle");
        Numbers();
        NeedsAMinionTarget();
        SummonsTwoFreshCopies();
        SilenceRemovesIt();
        OneSlotOneCopy();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Collectible && card.Cost == 4
            && card.Class == CardClass.PRIEST && card.Rarity == Rarity.COMMON,
            $"Grave Rune is a 4 mana Priest Common spell: {card.Cost} mana");
    }

    // 双方场上没有随从时没有出牌动作。
    private static void NeedsAMinionTarget()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD,
                MechanicProof.InHand(player, Id)).Length == 0,
            "with no minion on either board Grave Rune has no legal play");
    }

    // 场上的迅猛龙先吃 1 点伤（3/2 -> 剩 1 血），挂上墓地符文后打死：两个复制是满血的 3/2、不带亡语（新的复制，
    // 不是带临伤和附魔的快照）。迅猛龙死时场上没有别的随从，两个空位都够。
    private static void SummonsTwoFreshCopies()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, Raptor);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        var raptor = MechanicProof.InHand(player, Raptor);
        MechanicProof.Play(player, raptor);
        MechanicProof.Damage(game, player.BoardZone[0], 1);
        Check(player.BoardZone[0].Health == 1, $"the Raptor is damaged to 1 Health: {player.BoardZone[0].Health}");
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.BoardZone[0]);
        Check(player.BoardZone[0].HasDeathrattle, "the Raptor now has a Deathrattle");

        MechanicProof.Damage(game, player.BoardZone[0], 1);
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id == Raptor),
            $"two copies are summoned when the Raptor dies: {player.BoardZone.Count} minions");
        Check(player.BoardZone.All(m => m.AttackDamage == 3 && m.Health == 2),
            $"the copies are fresh 3/2s at full Health: "
            + string.Join(", ", player.BoardZone.Select(m => $"{m.AttackDamage}/{m.Health}")));
        Check(player.BoardZone.All(m => !m.HasDeathrattle),
            "the copies do not carry the granted Deathrattle");
    }

    // 沉默拆掉附魔和它带来的亡语：死时什么都不召唤。
    private static void SilenceRemovesIt()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id, MechanicProof.Boar);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        var boar = player.BoardZone[0];
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), boar);
        Check(boar.HasDeathrattle, "the Boar has the granted Deathrattle");
        boar.Silence();
        game.DeathProcessingAndAuraUpdate();
        Check(!boar.HasDeathrattle, "silencing the Boar strips the granted Deathrattle");
        MechanicProof.Damage(game, boar, 1);
        Check(player.BoardZone.IsEmpty, "nothing is summoned: the Deathrattle was silenced away");
    }

    // 场上七个随从，打给其中一个：它死时只有一个空位，只召唤一个复制（第二个召唤 STOP），场上还是七个。
    private static void OneSlotOneCopy()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        for (int i = 0; i < 7; i++)
            LeagueCardsProof.Summon(player, MechanicProof.Ogre);
        game.DeathProcessingAndAuraUpdate();
        Check(player.BoardZone.IsFull, "the board is full");
        var ids = player.BoardZone.Select(m => m.Id).ToHashSet();
        MechanicProof.Mana(player, 4);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id), player.BoardZone[0]);
        Check(player.BoardZone[0].HasDeathrattle, "the Ogre has the granted Deathrattle");
        MechanicProof.Damage(game, player.BoardZone[0], 7);
        Check(player.BoardZone.Count == 7 && player.BoardZone.Count(m => !ids.Contains(m.Id)) == 1,
            $"one free slot, one fresh copy: {player.BoardZone.Count} minions, "
            + player.BoardZone.Count(m => !ids.Contains(m.Id)) + " of them new");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("grave-rune", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Grave Rune was played in the smoke games");
        Console.WriteLine("  Grave Rune was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
