using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 手牌锁（只能打最左和最右的手牌）的规则场景，正面拦得住、反面拦不宽：中间的牌不列不出打、直接构造的打出任务也
// 被拦；打掉一张以后新的边上的能打；一张、两张手牌都在边上；到对手回合结束整个撤掉；抽到的牌落在最右能打；
// 被效果强行放进战场不受影响（Lock in hand 页 Notes）；英雄技能、结束回合照常，没有限制的玩家打什么都行。
// 限制本身由 Actions/HandLockRules 提供，这里用真·无法使用（MAW_014e2）这张附魔装上它。检查信息用英文。
internal static class HandLockProof
{
    private const string EnchantId = "MAW_014e2";
    private const string Wisp = MechanicProof.Wisp, Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre,
        Boar = MechanicProof.Boar, Fireball = "CS2_029", DirtyRat = "CFM_790";

    [GroupProof("hand-lock")]
    internal static void Run()
    {
        MiddleCardsAreNotOfferedAndNotAccepted();
        OneAndTwoCardHandsAreAllEdges();
        TheLockEndsWithTheOpponentsTurn();
        DrawnCardLandsOnTheRightAndIsPlayable();
        ForciblyPutIntoPlayIsUnaffected();
        OtherActionsAndOtherHandsStay();
    }

    // 四张手牌只有边上两张能打：Options 不列中间的、直接构造的打出任务被拒（带着 skipPrePhase 也一样）、
    // IsPlayableByPlayer 读 false；打掉最左的以后，新的最左能打，中间那张还是不能。
    private static void MiddleCardsAreNotOfferedAndNotAccepted()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Wisp, Raptor, Ogre, Boar);
        MechanicProof.Mana(foe, 10);
        HandLockRules.Restrict(foe, player.Hero, EnchantId);
        var wisp = MechanicProof.InHand(foe, Wisp);
        var raptor = MechanicProof.InHand(foe, Raptor);
        var ogre = MechanicProof.InHand(foe, Ogre);
        var boar = MechanicProof.InHand(foe, Boar);
        Check(foe.HandZone.Count == 4, "the locked hand holds four cards");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, wisp) != null, "the left-most card is offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, boar) != null, "the right-most card is offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, raptor) == null, "the second card is not offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, ogre) == null, "the third card is not offered");
        Check(wisp.IsPlayableByPlayer && boar.IsPlayableByPlayer, "the edge cards read IsPlayableByPlayer true");
        Check(!raptor.IsPlayableByPlayer && !ogre.IsPlayableByPlayer, "the middle cards read IsPlayableByPlayer false");
        Check(!game.Process(PlayCardTask.Any(foe, raptor)), "a directly built play task for the middle is rejected");
        Check(!Generic.PlayCard(foe, ogre, null, -1, 0, true), "a directly built play with skipPrePhase is rejected too");
        Check(foe.HandZone.Count == 4 && foe.BoardZone.Count == 0, "the rejected plays changed nothing");

        MechanicProof.Play(foe, wisp);
        Check(foe.BoardZone.Count == 1, "the left-most card was played");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, raptor) != null, "the new left-most card is offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, ogre) == null, "the middle card is still not offered");
        MechanicProof.Play(foe, raptor);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, ogre) != null, "the last middle card is an edge now");
        MechanicProof.Play(foe, ogre);
        MechanicProof.Play(foe, boar);
        Check(foe.HandZone.Count == 0 && foe.BoardZone.Count == 4, "the locked player emptied their hand card by card");
    }

    // 一张手牌在两条边上，两张手牌也都在边上：都能打。
    private static void OneAndTwoCardHandsAreAllEdges()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Ogre);
        MechanicProof.Mana(foe, 10);
        HandLockRules.Restrict(foe, player.Hero, EnchantId);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) != null,
            "the only card in hand is both edges and is offered");
        MechanicProof.SetHand(foe, Wisp, Ogre);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Wisp)) != null
            && MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) != null,
            "with two cards both are edges and both are offered");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Wisp));
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Ogre));
        Check(foe.HandZone.Count == 0, "both cards of the pair were played");
    }

    // 限制在对手的回合结束的那一刻整个撤掉：他下个回合想打哪张打哪张。
    private static void TheLockEndsWithTheOpponentsTurn()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Raptor, Ogre, Boar);
        MechanicProof.Mana(foe, 10);
        HandLockRules.Restrict(foe, player.Hero, EnchantId);
        Check(foe.AppliedEnchantments != null && foe.AppliedEnchantments.Any(e => e.Card.Id == EnchantId),
            "the restriction enchantment sits on the locked player");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) == null,
            "the middle card is not offered during the locked turn");
        MechanicProof.EndTurn(foe);
        Check(foe.AppliedEnchantments == null || !foe.AppliedEnchantments.Any(e => e.Card.Id == EnchantId),
            "the enchantment is gone right after the locked player's turn ends");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Raptor, Ogre);
        MechanicProof.Mana(foe, 10);
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) != null,
            "the next turn plays any card again");
    }

    // 限制期间抽到的牌落在最右，能打；原来的中间的牌还在中间。
    private static void DrawnCardLandsOnTheRightAndIsPlayable()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        LeagueCardsProof.PutOnTop(foe, Fireball);
        MechanicProof.SetHand(foe, Raptor, Ogre);
        MechanicProof.EndTurn(player);
        var fireball = foe.HandZone[foe.HandZone.Count - 1];
        Check(fireball.Card.Id == Fireball, $"the drawn card lands on the right end: {fireball.Card.Id}");
        MechanicProof.Mana(foe, 10);
        HandLockRules.Restrict(foe, player.Hero, EnchantId);
        Check(MechanicProof.Finds(foe, PlayerTaskType.PLAY_CARD, fireball).Length > 0, "the drawn right-most card is offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Raptor)) != null,
            "the left-most card is offered");
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(foe, Ogre)) == null,
            "the middle card is not offered");
        int health = player.Hero.Health;
        MechanicProof.Play(foe, fireball, player.Hero);
        Check(player.Hero.Health == health - 6, $"the drawn card was played and did its work: {health} to {player.Hero.Health}");
    }

    // Lock in hand 页 Notes：「Cards that are locked in the hand can still forcibly be put into play by effects like
    // Dirty Rat.」限制挂在玩家身上，拦的只是打出的动作：脏鼠的战吼照样把对面手里的随从拉进战场。
    private static void ForciblyPutIntoPlayIsUnaffected()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(foe, Raptor);
        HandLockRules.Restrict(foe, player.Hero, EnchantId);
        MechanicProof.SetHand(player, DirtyRat);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, DirtyRat));
        Check(foe.BoardZone.Count == 1 && foe.BoardZone[0].Card.Id == Raptor,
            "the effect put the opponent's hand minion into play while the lock was on");
        Check(foe.HandZone.Count == 0, "the summoned minion left the hand");
    }

    // 反面：没有限制的一方在自己回合里手牌随便打；被限制的一方英雄技能和结束回合照常。
    private static void OtherActionsAndOtherHandsStay()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        HandLockRules.Restrict(foe, player.Hero, EnchantId);
        MechanicProof.SetHand(player, Fireball, Wisp);
        MechanicProof.Mana(player, 10);
        Check(MechanicProof.Finds(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Fireball)).Length > 0
            && MechanicProof.Find(player, PlayerTaskType.PLAY_CARD, MechanicProof.InHand(player, Wisp)) != null,
            "the player without the lock is offered every card of their hand");
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Wisp, Raptor, Ogre, Boar);
        MechanicProof.Mana(foe, 10);
        var options = foe.Options();
        Check(options.Any(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER), "the hero power is still offered");
        Check(options.Any(t => t.PlayerTaskType == PlayerTaskType.END_TURN), "end turn is still offered");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
