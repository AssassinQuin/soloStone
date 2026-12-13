using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 光子炮台（SC_753，引擎文件 Sets/League/SC_753.cs）：2 费多职业普通法术，星灵，「造成$3点伤害。如果此牌消灭一个随从，
// 在本局对战中，你的星灵随从牌的法力值消耗减少（1）点。」
// 一张牌一组断言：卡表数值、要有目标、3 点伤害、没打死随从不给奖励、打死随从给自己挂上奖励（附魔在身上；
// 星灵法术和别的随从不减）、带法强、冒烟。牌表里今天没有星灵随从牌，「星灵随从减 1」的那一半只能查到附魔挂在玩家身上。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class PhotonCannonProof
{
    private const string Id = "SC_753", Reward = "SC_755e", Battery = "SC_759";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre;
    private const string Kobold = "CS2_142";       // 狗头人地卜师，2 费 2/2，法术强度 +1

    [GroupProof("card-SC_753")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, Reward);
        Numbers();
        ItNeedsATarget();
        ThreeDamageNoKill();
        TheKillGivesTheReward();
        SpellDamageAddsToIt();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 2 && card[GameTag.MULTIPLE_CLASSES] == 106 && card.Rarity == Rarity.COMMON
            && card[GameTag.SPELL_SCHOOL] == 0 && card.Text.Contains("3") && card.Text.Contains("Protoss"),
            $"Photon Cannon is a 2 mana multi-class common spell with no school: {card.Cost} mana, MULTIPLE_CLASSES {card[GameTag.MULTIPLE_CLASSES]}, rarity {card.Rarity}");
        var reward = Cards.FromId(Reward);
        Check(reward.Type == CardType.ENCHANTMENT && reward.Text.Contains("Protoss minions cost (1) less this game"),
            $"Psionic Power is the reward: {reward.Type}, {reward.Text}");
    }

    // 场上没有随从也能出（打英雄）；不带目标的那一种打出没有。
    private static void ItNeedsATarget()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        var cannon = First(player, Id);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, cannon) == null, "no play without a target");
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, cannon, foe.Hero) != null, "a hero is a legal target");
        var raptor = LeagueCardsProof.Summon(foe, Raptor);
        Check(MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, cannon, raptor) != null, "a minion is a legal target");
    }

    // 打在 6/7 上：剩 6/4，没有奖励。打在英雄脸上：掉 3 点血，没有奖励。
    private static void ThreeDamageNoKill()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Id);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Play(player, First(player, Id), ogre);
        Check(player.RemainingMana == 8 && ogre.AttackDamage == 6 && ogre.Health == 4, $"3 damage to the Ogre: {ogre.AttackDamage}/{ogre.Health}");
        Check(!HasReward(player), "no minion died: no reward");
        MechanicProof.Play(player, First(player, Id), foe.Hero);
        Check(foe.Hero.Health == 27 && !HasReward(player), $"3 damage to the hero: {foe.Hero.Health} Health, no reward");
    }

    // 打死对面的 3/2：奖励挂在玩家身上。手里有护盾充能器（星灵法术）和迅猛龙：它们都不减（奖励只管星灵随从牌）。
    private static void TheKillGivesTheReward()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id, Battery, Raptor);
        game.DeathProcessingAndAuraUpdate();
        var raptor = LeagueCardsProof.Summon(foe, Raptor);
        MechanicProof.Play(player, First(player, Id), raptor);
        game.DeathProcessingAndAuraUpdate();
        Check(raptor.Zone == foe.GraveyardZone && HasReward(player), "the Raptor died and the reward is on the player");
        Check(Cost(player, Battery) == 2 && Cost(player, Raptor) == 2,
            $"a Protoss spell and an ordinary minion cost the same: {Cost(player, Battery)}, {Cost(player, Raptor)}");
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(game.Player2);
        Check(HasReward(player), "the reward stays for the rest of the game");
    }

    // 法术强度 +1 在场：打的是 4，6/7 剩 6/3。
    private static void SpellDamageAddsToIt()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.Mana(player, 10);
        MechanicProof.SetHand(player, Id);
        LeagueCardsProof.Summon(player, Kobold);
        var ogre = LeagueCardsProof.Summon(foe, Ogre);
        MechanicProof.Play(player, First(player, Id), ogre);
        Check(ogre.Health == 3, $"with Spell Damage +1 it deals 4: {ogre.AttackDamage}/{ogre.Health}");
    }

    private static SabberStoneCore.Model.Entities.IPlayable First(Controller player, string id) =>
        player.HandZone.First(c => c.Card.Id == id);

    private static bool HasReward(Controller player) =>
        player.AppliedEnchantments != null && player.AppliedEnchantments.Any(e => e.Card.Id == Reward);

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("photon-cannon", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Photon Cannon was played in the smoke games");
        Console.WriteLine("  Photon Cannon was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static int Cost(Controller player, string id) => MechanicProof.InHand(player, id).Cost;

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
