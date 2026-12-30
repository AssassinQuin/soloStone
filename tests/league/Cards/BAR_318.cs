// 银叶草药膏（BAR_318，引擎文件 Sets/League/BAR_318.cs）的逐卡证明：卡表数值、卡面文本、
// 每条能力一组断言（场景断结果，不做冒烟替代）、末尾一行冒烟局。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class SilverleafPoisonProof
{
    private const string Id = "BAR_318";
    private const string Grant = "BAR_318e";
    private const string Axe = "CS2_080";                 // 刺客之刃（4 费 2/5 盗贼武器）
    private const string Raptor = MechanicProof.Raptor;   // 2 费 3/2

    [GroupProof("card-BAR_318")]
    internal static void Run()
    {
        MechanicProof.Registered(Id);
        Numbers();
        NeedsAWeapon();
        HeroAttacksDrawsACard();
        DiesWithTheWeapon();
        Smoke();
    }

    // 卡表行（facts/league/wild.json）的真实数值——生成器预填，不许手抄。
    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.SPELL && card.Cost == 1 && card[GameTag.ATK] == 0 && card[GameTag.HEALTH] == 0
            && card.Class == CardClass.ROGUE && card.Rarity == Rarity.COMMON,
            $"Silverleaf Poison is a 1 mana {card[GameTag.ATK]}/{card[GameTag.HEALTH]} rogue common: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        string text = System.Text.RegularExpressions.Regex.Replace(
            card.Text.Replace("[x]", "").Replace("<b>", "").Replace("</b>", "").Replace("\n", " "), @"\s+", " ");
        Check(text.Contains("Give your weapon \"After your hero attacks, draw a card.\""), $"its text: {text}");
        // 附魔（BAR_318e）是运行时构造的定义（REV_316e 的同一条）：在卡表里查得到、
        // 行为声明在卡表实例上、且没有联赛行。
        var grant = Cards.FromId(Grant);
        Check(grant != null && grant.Power != null && grant.Implemented
            && !SabberStoneCore.Loader.LeagueFacts.HasCardTableRow(Grant),
            "the weapon enchantment declares its behaviour on the runtime card-table instance");
        Check(grant.Type == CardType.ENCHANTMENT && grant.Text.Contains("After your hero attacks, draw a card."),
            $"the weapon enchantment carries the retail text: {grant.Text}");
    }

    // 没有武器放不出去；装上武器才有出牌选项。
    private static void NeedsAWeapon()
    {
        var game = ProofScaffold.NewGame(CardClass.ROGUE);
        var player = game.Player1;
        MechanicProof.SetHand(player, Id);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id)).Length == 0,
            "without a weapon Silverleaf Poison has no play option");
        Equip(player);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Id)).Length > 0,
            "with a weapon equipped the play is offered");
    }

    // 英雄攻击后抽一张牌：一刀一张，耐久照掉。
    private static void HeroAttacksDrawsACard()
    {
        var game = ProofScaffold.NewGame(CardClass.ROGUE);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);            // 3/2：刺客之刃 2 点，挨完剩 1 血
        Equip(player);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var weapon = player.Hero.Weapon;
        Check(ProofScaffold.Enchantments(weapon, Grant) == 1, "the enchantment sits on the weapon");
        Check(player.HandZone.Count == 0, "playing the poison left the hand empty");
        Check(game.Process(HeroAttackTask.Any(player, foe.BoardZone.Single(m => m.Card.Id == Raptor))), "the hero attacks the raptor");
        game.DeathProcessingAndAuraUpdate();
        Check(weapon.Durability == 4, $"the attack used one durability: {weapon.Durability}");
        Check(player.HandZone.Count == 1, "the hero attack drew one card");
    }

    // 附魔跟着武器走：换上没有涂过的新武器再打，不再抽牌。
    private static void DiesWithTheWeapon()
    {
        var game = ProofScaffold.NewGame(CardClass.ROGUE);
        var player = game.Player1;
        var foe = game.Player2;
        ProofScaffold.Summon(foe, Raptor);
        Equip(player);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        Equip(player);   // 换新武器：旧武器（连同附魔）进墓地
        Check(player.Hero.Weapon.Durability == 5, "the setup puts a fresh weapon on");
        Check(game.Process(HeroAttackTask.Any(player, foe.Hero)), "the hero attacks the enemy hero");
        game.DeathProcessingAndAuraUpdate();
        Check(player.HandZone.Count == 0, "the fresh weapon draws nothing");
        Check(ProofScaffold.Enchantments(player.Hero.Weapon, Grant) == 0,
            "the enchantment stayed with the old weapon");
    }

    // 直接把武器装上英雄（不走出牌流程；战斧没触发，草药膏的附魔挂的是武器实体）。
    private static void Equip(Controller player)
    {
        var weapon = Entity.FromCard(player, Cards.FromId(Axe)) as Weapon;
        player.Hero.AddWeapon(weapon);
    }

    private static void Smoke()
    {
        var deck = ProofScaffold.SmokeDeck(Cards.FromId("HERO_03").AssetId, "silverleaf-smoke",
            new[] { Id, Axe }.Concat(MechanicProof.Classics.Take(13)).ToArray());
        var run = MechanicProof.SmokeList("silverleaf", deck, null, 8);
        Check(run.Played.GetValueOrDefault(Id) > 0, "Silverleaf Poison was played in the smoke games");
        Console.WriteLine($"  Silverleaf Poison was played {run.Played.GetValueOrDefault(Id)} times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
