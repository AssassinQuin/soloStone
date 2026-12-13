using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 公诉人梅尔特拉尼克斯（MAW_014，引擎文件 Sets/League/MAW_014.cs）：4 费 2/6 的恶魔猎手传说随从（恶魔），
// 「战吼：你的对手在其下回合中只能使用最左边和最右边的牌。」规则的完整场景在 HandLockProof（hand-lock），
// 这里一张牌一组断言：卡表数值（含真·无法使用 MAW_014e2 那张附魔）、战吼装上限制、只拦对手不拦自己、
// 对手只有边上两张能打、打掉一张新的边上能打、他回合一结束限制就没了、冒烟。检查信息用英文。
internal static class ProsecutorMeltranixProof
{
    private const string Id = "MAW_014";
    private const string EnchantId = "MAW_014e2";
    private const string Wisp = MechanicProof.Wisp, Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre,
        Boar = MechanicProof.Boar, Fireball = "CS2_029";

    [GroupProof("card-MAW_014")]
    internal static void Run()
    {
        MechanicProof.Registered(Id, EnchantId);
        Numbers();
        BattlecryLocksOnlyTheOpponentsNextTurn();
        TheLockLiftsRightAfterTheOpponentsTurn();
        Smoke();
    }

    private static void Numbers()
    {
        var card = Cards.FromId(Id);
        Check(card.Type == CardType.MINION && card.Cost == 4 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 6
            && card[GameTag.CARDRACE] == (int)Race.DEMON && card.Class == CardClass.DEMONHUNTER
            && card.Rarity == Rarity.LEGENDARY && card[GameTag.COLLECTIBLE] == 1 && card[GameTag.ELITE] == 1
            && card[GameTag.BATTLECRY] == 1,
            $"Prosecutor Mel'tranix is a 4 mana 2/6 legendary Demon Hunter Demon with a Battlecry: {card.Cost} mana,"
            + $" {card[GameTag.ATK]}/{card[GameTag.HEALTH]}, race {card[GameTag.CARDRACE]}, {card.Class}, {card.Rarity},"
            + $" battlecry {card[GameTag.BATTLECRY]}");
        var enchant = Cards.FromId(EnchantId);
        Check(enchant.Type == CardType.ENCHANTMENT && enchant.Class == CardClass.DEMONHUNTER,
            $"the enchantment {EnchantId} is a Demon Hunter enchantment: {enchant.Type}, {enchant.Class}");
        Check(card.Text.Replace("\n", " ").Contains("left-"), "the row text is the lock text");
    }

    // 战吼把限制装到对手身上（这一刻就在），自己的一方随便打；对手的下一个回合里只有边上两张能打，
    // 打掉最左的以后新的最左能打，中间的直接构造的打出任务还是被拒。
    private static void BattlecryLocksOnlyTheOpponentsNextTurn()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id, Fireball, Wisp);
        MechanicProof.Mana(player, 10);
        var meltranix = (Minion)MechanicProof.InHand(player, Id);
        MechanicProof.Play(player, meltranix);
        Check(player.BoardZone[0] == meltranix && meltranix.AttackDamage == 2 && meltranix.Health == 6,
            $"Mel'tranix entered play at 2/6: {meltranix.AttackDamage}/{meltranix.Health}");
        Check(player.RemainingMana == 6, "the Battlecry cost 4 Mana Crystals");
        Check(foe.AppliedEnchantments != null && foe.AppliedEnchantments.Any(e => e.Card.Id == EnchantId),
            "the lock enchantment sits on the opponent right after the Battlecry");
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Fireball)).Length > 0
            && MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Wisp)) != null,
            "my own hand plays everything while the opponent is locked");

        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Wisp, Raptor, Ogre, Boar);
        MechanicProof.Mana(foe, 10);
        var (wisp, raptor, ogre, boar) = (MechanicProof.InHand(foe, Wisp), MechanicProof.InHand(foe, Raptor),
            MechanicProof.InHand(foe, Ogre), MechanicProof.InHand(foe, Boar));
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, wisp) != null
            && MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, boar) != null,
            "the opponent's turn offers exactly the two edge cards");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, raptor) == null
            && MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, ogre) == null,
            "the middle cards are not offered");
        Check(!game.Process(PlayCardTask.Any(foe, ogre)), "a directly built play of a middle card is rejected");

        MechanicProof.Play(foe, wisp);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, raptor) != null,
            "after the left card is played the new left-most is offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, ogre) == null, "the middle is still locked");
        MechanicProof.Play(foe, raptor);
        MechanicProof.Play(foe, ogre);
        MechanicProof.Play(foe, boar);
        Check(foe.HandZone.Count == 0 && foe.BoardZone.Count == 4, "the opponent played down their locked hand");
    }

    // 对手回合一结束，附魔整个撤掉；再轮到他时打什么都行。
    private static void TheLockLiftsRightAfterTheOpponentsTurn()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Ogre);
        MechanicProof.Mana(foe, 10);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) != null,
            "the only card in the locked hand is both edges");
        MechanicProof.EndTurn(foe);
        Check(foe.AppliedEnchantments == null || !foe.AppliedEnchantments.Any(e => e.Card.Id == EnchantId),
            "the enchantment is gone the moment the opponent's turn ends");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Raptor, Ogre);
        MechanicProof.Mana(foe, 10);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) != null
            && MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Raptor)) != null,
            "the opponent's next turn plays any card again");
    }

    private static void Smoke()
    {
        var run = MechanicProof.Smoke("prosecutor-meltranix", new[] { Id }.Concat(MechanicProof.Classics).ToArray());
        Check(run.Played.GetValueOrDefault(Id) > 0, "Prosecutor Mel'tranix was played in the smoke games");
        Console.WriteLine("  Prosecutor Mel'tranix was played " + run.Played.GetValueOrDefault(Id)
            + " times in the smoke games");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
