using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 反制（Actions/CounterRules）：一张牌挂在场上，对手直接打出的下一张这种牌被移出对局、不生效。样本是剑圣奥卡尼（TSC_032，
// 战吼挂上）和异议（MAW_006，秘密）。规则出处写在 CounterRules 的注释里。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class CounterProof
{
    private const string Okani = "TSC_032", Objection = "MAW_006", MinionCounter = "TSC_032t", SpellCounter = "TSC_032t2";
    private const string Engineer = "EX1_015", Fireball = "CS2_029", Auctioneer = "EX1_095", Bob = "BG31_BOB", Freeze = "BG31_BOBt";
    private const string Floop = "BOT_434";
    private const string Boar = MechanicProof.Boar, Raptor = MechanicProof.Raptor;

    [GroupProof("counter")]
    internal static void Run()
    {
        MechanicProof.Registered(Okani, Objection, MinionCounter, SpellCounter);
        AMinionIsCounteredBeforeItEntersPlay();
        ACounteredPlayLeavesNoTriggerArmed();
        ASpellIsCounteredAfterThePlaysOwnTriggers();
        ASpellCastByAnEffectIsNotStopped();
        TheCounterLastsWhileItsHolderIsInPlay();
        TheFirstHolderGoesOffOnce();
        AHolderDoesNotCounterItsOwnSide();
        ASecretIsRevealedAndLeaves();
        ASecretAndAMinionUseOneCounter();
    }

    // 工程师学徒被反制：不进战场、战吼不触发、法力白费、移出对局（不在墓地，复活不回来）；再打一张随从照常进战场。
    private static void AMinionIsCounteredBeforeItEntersPlay()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var okani = OkaniAcross(game, player, MinionCounter, Engineer, Raptor);
        var engineer = (Minion)MechanicProof.InHand(player, Engineer);
        int hand = player.HandZone.Count;
        MechanicProof.Play(player, engineer);
        Check(!player.BoardZone.Any(), "the countered minion is not on the board");
        Check(engineer.Zone.Type == Zone.SETASIDE && engineer[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME,
            $"it left the game: zone {engineer.Zone.Type}, tag {engineer[GameTag.ZONE]}");
        Check(!player.GraveyardZone.Contains(engineer) && !player.HandZone.Contains(engineer) && engineer.Zone != player.DeckZone,
            "it is in neither the graveyard, the hand nor the deck: a Resurrection effect cannot return it");
        Check(player.HandZone.Count == hand - 1, $"its Battlecry (draw a card) did not run: hand {player.HandZone.Count}, was {hand}");
        Check(player.RemainingMana == 8, $"the 2 Mana Crystals were spent: {player.RemainingMana} left of 10");
        Check(!CounterRules.Holds(okani, CardType.MINION), "the counter is used up");
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        Check(player.BoardZone.Count == 1 && player.BoardZone[0].Card.Id == Raptor, "the next minion enters play");
    }

    // 火球术被反制：不造成伤害、法力白费、进墓地；打出法术自己的触发照常（规则本：法术反制拦不住这一阶段的触发）。
    private static void ASpellIsCounteredAfterThePlaysOwnTriggers()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var okani = OkaniAcross(game, player, SpellCounter, Fireball);
        LeagueCardsProof.Summon(player, Auctioneer);
        game.DeathProcessingAndAuraUpdate();
        var fireball = (Spell)MechanicProof.InHand(player, Fireball);
        int hand = player.HandZone.Count, health = player.Opponent.Hero.Health;
        MechanicProof.Play(player, fireball, player.Opponent.Hero);
        Check(player.Opponent.Hero.Health == health, "the countered spell dealt no damage");
        Check(player.RemainingMana == 10 - Cards.FromId(Fireball).Cost,
            $"the {Cards.FromId(Fireball).Cost} Mana Crystals were spent: {player.RemainingMana} left of 10");
        Check(fireball.Zone == player.GraveyardZone, "the spell is sent to the Graveyard");
        Check(player.HandZone.Count == hand, $"Gadgetzan Auctioneer drew a card for the play: hand {player.HandZone.Count}, was {hand}");
        Check(!CounterRules.Holds(okani, CardType.SPELL), "the counter is used up");
    }

    // 效果施放的法术不经过打出，不被拦：酒保鲍勃（随从）进战场，他战吼施放的「冻结商店」照常冻结。
    private static void ASpellCastByAnEffectIsNotStopped()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var okani = OkaniAcross(game, player, SpellCounter, Bob);
        var raptor = LeagueCardsProof.Summon(player.Opponent, Raptor);
        MechanicProof.Play(player, MechanicProof.InHand(player, Bob));
        Check(MechanicProof.PendingOptions(game, player) == 4, "Bob offers his four tricks");
        MechanicProof.Answer(game, player, p => p.Card.Id == Freeze);
        Check(raptor.IsFrozen, "the trick Bob's Battlecry cast froze the enemy minion");
        Check(player.BoardZone.Any(m => m.Card.Id == Bob), "Bob himself entered play");
        Check(CounterRules.Holds(okani, CardType.SPELL), "the counter is still held");
    }

    // 挂着反制的随从死了，反制就没有了。
    private static void TheCounterLastsWhileItsHolderIsInPlay()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var okani = OkaniAcross(game, player, MinionCounter, Raptor);
        MechanicProof.Damage(game, okani, 10);
        game.DeathProcessingAndAuraUpdate();
        Check(okani.Zone.Type == Zone.GRAVEYARD, "Okani died");
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        Check(player.BoardZone.Count == 1, "with its holder gone the next minion enters play");
    }

    // 两个奥卡尼各挂一个反制随从：打出的随从各用掉一个，先打出的那个先用（页面：the first one；引擎的入场顺序），不看它站在
    // 场上哪一边；第三张随从进战场。
    private static void TheFirstHolderGoesOffOnce()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Okani, Okani);
        MechanicProof.Mana(foe, 10);
        var first = PlayOkani(game, foe);
        var second = PlayOkani(game, foe);
        Check(first.Zone == foe.BoardZone && second.Zone == foe.BoardZone && first.OrderOfPlay < second.OrderOfPlay
            && CounterRules.Holds(first, CardType.MINION) && CounterRules.Holds(second, CardType.MINION),
            $"two Okanis are in play, the first one played stamped first, each holding a counter against minions");
        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(player, Boar, Boar, Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, InHand(player, Boar));
        Check(player.BoardZone.Count == 0 && !CounterRules.Holds(first, CardType.MINION) && CounterRules.Holds(second, CardType.MINION),
            "the first minion is countered and uses up the counter of the Okani played first only");
        Check(foe.BoardZone.Count == 2, "both Okanis are still in play: each keeps its own counter");
        MechanicProof.Play(player, InHand(player, Boar));
        Check(player.BoardZone.Count == 0 && !CounterRules.Holds(second, CardType.MINION), "the second minion is countered by the second Okani");
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        Check(player.BoardZone.Count == 1, "the third minion enters play: no counter is left");
    }

    // 反制只拦对手打出的牌：主人自己打出的随从照常进战场，反制还挂着。
    private static void AHolderDoesNotCounterItsOwnSide()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Okani, Raptor);
        MechanicProof.Mana(foe, 10);
        var okani = PlayOkani(game, foe);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Raptor));
        Check(foe.BoardZone.Count == 2 && CounterRules.Holds(okani, CardType.MINION),
            "its owner's own minion entered play and the counter is still held");
    }

    // 异议：在秘密区里就挂着；对手打出的随从被反制，秘密翻开、进墓地；再打一张照常。
    private static void ASecretIsRevealedAndLeaves()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var objection = PlayObjection(game, foe);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Raptor));
        Check(foe.BoardZone.Count == 1, "its owner's own minion is not countered");
        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(player, Raptor, Boar);
        MechanicProof.Mana(player, 10);
        var raptor = (Minion)MechanicProof.InHand(player, Raptor);
        MechanicProof.Play(player, raptor);
        Check(player.BoardZone.Count == 0 && raptor[GameTag.ZONE] == (int)Zone.REMOVEDFROMGAME, "the opponent's minion is countered");
        Check(objection[GameTag.REVEALED] == 1 && objection.Zone == foe.GraveyardZone && foe.SecretZone.Count == 0,
            "the Secret is revealed and leaves the Secret zone for the Graveyard");
        MechanicProof.Play(player, InHand(player, Boar));
        Check(player.BoardZone.Count == 1, "the next minion enters play");
    }

    // 异议和奥卡尼都反制随从：一张随从只用掉一个（异议页 25.4.0 的补丁记录）。异议先打出、先入场，所以先用的是它。
    private static void ASecretAndAMinionUseOneCounter()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var objection = PlayObjection(game, foe);
        MechanicProof.SetHand(foe, Okani);
        var okani = PlayOkani(game, foe);
        Check(foe.SecretZone.Count == 1 && CounterRules.Holds(okani, CardType.MINION), "a Secret and a minion both hold a counter against minions");
        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(player, Boar, Boar, Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, InHand(player, Boar));
        Check(player.BoardZone.Count == 0 && objection.Zone == foe.GraveyardZone && CounterRules.Holds(okani, CardType.MINION),
            "one minion played: the Secret goes off, the minion keeps its counter");
        MechanicProof.Play(player, InHand(player, Boar));
        Check(player.BoardZone.Count == 0 && !CounterRules.Holds(okani, CardType.MINION), "the second minion uses up Okani's counter");
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        Check(player.BoardZone.Count == 1, "the third minion enters play");
    }

    // 对面（player 的对手）在自己的回合打出奥卡尼、选「反制随从」，再把回合交还；player 手里是 hand，法力摆满。
    // 被反制的随从不进战场，也不发「打出之后」的事件：为这一次打出验过的触发要撤掉，不然一直挂着，下一个同种事件来就触发，
    // 不管是谁打的。翻出来的是怪物博士弗洛普（BOT_434，上游的基础卡：「在你的手牌中时，它是你上一个打出的随从的 3/4 复制」）：
    // 自己的随从被奥卡尼反制以后，对手打出的下一张牌被弗洛普当成了「自己打出的随从」，弗洛普变成它的复制，还归了对手，
    // 列得出来、付不了钱，对局停在那里（2026-12-13 的 39,060 局里 3 局没打完）。现在弗洛普不变；自己打出的随从照常被复制。
    // 末尾一条：手牌里一张不归自己的牌不被列出来（列出来的打出引擎都接受）。
    private static void ACounteredPlayLeavesNoTriggerArmed()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Okani);
        MechanicProof.Mana(player, 10);
        var okani = PlayOkani(game, player);
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Floop, Engineer, Raptor);
        MechanicProof.Mana(foe, 10);
        var floop = MechanicProof.InHand(foe, Floop);
        Check(floop.Card.Id == Floop, "Floop is himself while none of his owner's minions was played");
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Engineer));
        Check(foe.BoardZone.Count == 0 && !CounterRules.Holds(okani, CardType.MINION), "the minion is countered before it enters play");
        Check(floop.Card.Id == Floop && floop.Zone == foe.HandZone, "a countered minion was not played: Floop does not copy it");

        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(player, Raptor);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        Check(player.BoardZone.Count == 2, "the other player's minion enters play: no counter is left");
        Check(floop.Card.Id == Floop, "Floop in the opponent's hand does not copy the other player's minion");
        Check(floop.Controller == foe, "Floop is still his owner's card");

        MechanicProof.EndTurn(player);
        MechanicProof.Mana(foe, 10);
        MechanicProof.Play(foe, MechanicProof.InHand(foe, Raptor));
        Check(floop.Card.Id == Raptor && floop.Controller == foe && floop.Zone == foe.HandZone,
            $"a minion his owner plays is copied as before: Floop is {floop.Card.Id}");

        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, floop) != null, "the copy in its owner's hand is offered");
        floop.Controller = player;
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, floop) == null,
            "a card in the hand that is not the player's own is not offered: the engine could not pay for it");
        floop.Controller = foe;
        Check(MechanicProof.Find(foe, PlayerTaskType.PLAY_CARD, floop) != null, "offered again once it is the player's own");
    }

    private static Minion OkaniAcross(Game game, Controller player, string choice, params string[] hand)
    {
        var foe = player.Opponent;
        MechanicProof.EndTurn(player);
        MechanicProof.SetHand(foe, Okani);
        MechanicProof.Mana(foe, 10);
        var okani = PlayOkani(game, foe, choice);
        MechanicProof.EndTurn(foe);
        MechanicProof.SetHand(player, hand);
        MechanicProof.Mana(player, 10);
        return okani;
    }

    // 在自己的回合从手里打出奥卡尼，选「反制随从」（或 choice 那一种）。
    private static Minion PlayOkani(Game game, Controller player, string choice = MinionCounter)
    {
        var okani = (Minion)player.HandZone.First(c => c.Card.Id == Okani);
        MechanicProof.Play(player, okani);
        MechanicProof.Answer(game, player, p => p.Card.Id == choice);
        Check(okani.Zone == player.BoardZone && !Generic.HasDecisionPlay(player), "Okani is in play and his Battlecry is finished");
        return okani;
    }

    // 对面先到自己的回合，打出异议。
    private static Spell PlayObjection(Game game, Controller player)
    {
        MechanicProof.EndTurn(player.Opponent);
        MechanicProof.SetHand(player, Objection, Raptor);
        MechanicProof.Mana(player, 10);
        var objection = (Spell)MechanicProof.InHand(player, Objection);
        MechanicProof.Play(player, objection);
        Check(objection.Zone == player.SecretZone && player.SecretZone.Count == 1, "the Secret sits in the Secret zone");
        return objection;
    }

    // 手里可能有两张一样的牌（两张野猪）：取最左边那张，不用 InHand（它要求唯一）。
    private static IPlayable InHand(Controller player, string id)
    {
        var first = player.HandZone.First(c => c.Card.Id == id);
        Check(first.Zone.Type == Zone.HAND, "the card is in the hand: " + id);
        return first;
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
