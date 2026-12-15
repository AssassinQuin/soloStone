using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 无敌（RLK_592，引擎文件 Sets/League/RLK_592.cs）：8 费 5/5 的中立传说亡灵随从，复生，
// 「战吼，亡语：随机使另一个友方亡灵获得+5/+5和嘲讽。」断言：卡表数值和复生、
// 战吼只给另一个友方亡灵（带嘲讽）、复生回来后死掉的亡语再给一次、没有别的亡灵就什么都不发生、冒烟。
// 另一个友方亡灵用史诗的战场军官（AV_122? 不行，那个是德莱尼）——用传奇的神秘挑战者不行，直接用本批的亡灵：
// 感染的食尸鬼（RLK_653，5 费 5/4 亡灵，本批已实现）。
internal static class RLK_592Proof
{
    private const string Id = "RLK_592";
    private const string Ghoul = "RLK_653";

    [GroupProof("card-RLK_592")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, "RLK_592e", Ghoul);
        Numbers();
        BattlecryBuffsAnotherUndead();
        DeathrattleBuffsAgain();
        NoOtherUndeadNothingHappens();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Collectible && card.Cost == 8 && card[GameTag.ATK] == 5 && card[GameTag.HEALTH] == 5
            && card.Class == CardClass.NEUTRAL && card.Rarity == Rarity.LEGENDARY && card[GameTag.DEATHRATTLE] == 1
            && card[GameTag.REBORN] == 1 && card.IsRace(Race.UNDEAD),
            $"Invincible is an 8 mana 5/5 neutral legendary Undead with Reborn: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, REBORN {card[GameTag.REBORN]}");
    }

    private static void BattlecryBuffsAnotherUndead()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Ghoul);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var ghoul = player.BoardZone.First(m => m.Card.Id == Ghoul);
        Check(ghoul.AttackDamage == 10 && ghoul.Health == 9 && ghoul.HasTaunt,
            $"the friendly Ghoul got +5/+5 and Taunt: {ghoul.AttackDamage}/{ghoul.Health}, Taunt {ghoul.HasTaunt}");
        Check(player.BoardZone.Count == 2 && player.BoardZone.All(m => m.Card.Id != Id || (m.AttackDamage == 5 && !m.HasTaunt)),
            "Invincible itself did not buff itself");
    }

    private static void DeathrattleBuffsAgain()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, Ghoul);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var invincible = player.BoardZone.Last(m => m.Card.Id == Id);
        MechanicProof.Damage(game, invincible, 5);
        // 复生：带着 1 点血回到场上（5/1）；亡语已经给食尸鬼加过一次（10/9 -> 15/14）。
        var reborn = player.BoardZone.First(m => m.Card.Id == Id);
        Check(reborn.AttackDamage == 5 && reborn.Health == 1,
            $"Reborn brings it back with 1 Health (5/1): {string.Join(", ", player.BoardZone.Select(m => m.Card.Id + " " + m.AttackDamage + "/" + m.Health))}");
        var ghoul = player.BoardZone.First(m => m.Card.Id == Ghoul);
        Check(ghoul.AttackDamage == 15 && ghoul.Health == 14 && ghoul.HasTaunt,
            $"the Battlecry and the Deathrattle each buffed the only candidate: {ghoul.AttackDamage}/{ghoul.Health}");
        // 复生体再死一次：亡语再触发一次，食尸鬼再叠一层（15/14 -> 20/19），复生体消失。
        MechanicProof.Damage(game, reborn, 5);
        Check(player.BoardZone.Count(m => m.Card.Id == Id) == 0, "the Reborn body died for good");
        ghoul = player.BoardZone.First(m => m.Card.Id == Ghoul);
        Check(ghoul.AttackDamage == 20 && ghoul.Health == 19,
            $"the second Deathrattle buffed the only candidate again: {ghoul.AttackDamage}/{ghoul.Health}");
    }

    private static void NoOtherUndeadNothingHappens()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, MechanicProof.Golem);
        MechanicProof.SetHand(player, Id);
        game.DeathProcessingAndAuraUpdate();
        MechanicProof.Mana(player, 8);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Check(player.BoardZone.Count == 2, $"played with only a non-Undead friend: {Board(player)}");
        var golem = player.BoardZone.First(m => m.Card.Id == MechanicProof.Golem);
        Check(golem.AttackDamage == 7 && golem.Health == 7 && !golem.HasTaunt,
            $"the non-Undead friend got nothing: {golem.AttackDamage}/{golem.Health}");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("invincible", new[] { Id, Ghoul }.Concat(MechanicProof.Classics.Take(13)).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Invincible was played in the smoke games");
        Console.WriteLine("  Invincible was played " + run.Played.GetValueOrDefault(Id) + " times in the smoke games");
    }

    private static string Board(Controller player) => string.Join(", ", player.BoardZone.Select(m => m.Card.Id));

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
