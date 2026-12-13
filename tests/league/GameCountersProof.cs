using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

// 本局的计数（Actions/GameCountersRules：抽到、打出、被消灭，记在每个玩家身上）的规则场景。第一张用它的卡是无界空宇
// （Sets/League/GDB_142.cs），卡自己的文本在 Cards/GDB_142.cs。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GameCountersProof
{
    private const string Intellect = "CS2_023";     // 奥术智慧：3 费，抽两张牌
    private const string Frostbolt = "CS2_024";     // 寒冰箭：2 费，造成 3 点伤害并冻结
    private const string Sphere = "SCH_259";        // 感知宝珠：1 费 0/4 武器
    private const string Raptor = MechanicProof.Raptor, Ogre = MechanicProof.Ogre, Wisp = MechanicProof.Wisp;

    [GroupProof("game-counters")]
    internal static void Run()
    {
        EachPlayerCountsItsOwn();
        Plays();
        MinionsAndWeaponsThatDie();
        CardsDestroyedOffTheBoard();
        BurntCards();
        LeavingAnyOtherWayIsNotDestroyed();
    }

    // 开局发牌不是抽牌；先手在自己的第 1 回合开始抽一张（负责人的真实对局日志里就是这样，见 PITFALLS），之后各自的回合开始各抽一张，各记在各自身上。
    private static void EachPlayerCountsItsOwn()
    {
        var game = MechanicProof.NewGame();
        var (first, second) = (game.Player1, game.Player2);
        Check(Total(first) == 1 && Drawn(first) == 1 && Total(second) == 0,
            $"the opening deal draws nothing and the first player's first turn draws one: first {Drawn(first)}/{Played(first)}/{Destroyed(first)}, second {Total(second)}");
        MechanicProof.EndTurn(first);
        Check(Drawn(second) == 1 && Drawn(first) == 1, $"the second player's first turn draws one card: {Drawn(second)} and {Drawn(first)}");
        MechanicProof.SetHand(second, Intellect);
        MechanicProof.Mana(second, 10);
        MechanicProof.Play(second, MechanicProof.InHand(second, Intellect));
        Check(Drawn(second) == 3 && Played(second) == 1, $"a card that draws counts as draws: Arcane Intellect makes {Drawn(second)} draws and {Played(second)} play");
        Check(Total(first) == 1, "the other player's counts do not move");
        MechanicProof.EndTurn(second);
        Check(Drawn(first) == 2, "then the first player's next turn draws one more");
    }

    private static void Plays()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Raptor, Frostbolt);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Raptor));
        MechanicProof.Play(player, MechanicProof.InHand(player, Frostbolt), foe.Hero);
        Check(Played(player) == 2 && Played(foe) == 0, $"a minion and a spell played are two plays: {Played(player)} and {Played(foe)}");
        Check(Drawn(player) == 1 && Destroyed(player) == 0, "playing destroys nothing; the only draw is the turn's own");
    }

    // 随从死于伤害、被效果消灭各算一次，记在持有者身上；武器耐久掉光、被别的武器换掉各算一次。
    private static void MinionsAndWeaponsThatDie()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var wounded = LeagueCardsProof.Summon(player, Raptor);
        var destroyed = LeagueCardsProof.Summon(player, Raptor);
        var theirs = LeagueCardsProof.Summon(foe, Raptor);
        MechanicProof.Damage(game, wounded, 3);
        Check(wounded.Zone == player.GraveyardZone && Destroyed(player) == 1, "a minion that dies from damage is one destroyed card");
        var effect = Entity.FromCard(player, Cards.FromId(Wisp));
        new DestroyTask(EntityType.TARGET).Process(game, player, effect, destroyed, null);
        game.DeathProcessingAndAuraUpdate();
        Check(destroyed.Zone == player.GraveyardZone && Destroyed(player) == 2, "a minion destroyed by an effect is one more");
        MechanicProof.Damage(game, theirs, 3);
        Check(Destroyed(foe) == 1 && Destroyed(player) == 2, "the count that moves is the owner's");
        Equip(player);
        player.Hero.Weapon.Damage = 4;
        game.DeathProcessingAndAuraUpdate();
        Check(player.Hero.Weapon == null && Destroyed(player) == 3,
            $"a weapon that runs out of Durability is one destroyed card: weapon {player.Hero.Weapon?.Card.Id ?? "none"}, counts {Drawn(player)}/{Played(player)}/{Destroyed(player)}");
        Equip(player);
        Equip(player);
        Check(Destroyed(player) == 4 && player.GraveyardZone.Count(p => p is Weapon) == 2,
            $"a weapon replaced by another is destroyed too: counts {Drawn(player)}/{Played(player)}/{Destroyed(player)}, weapons in the graveyard {player.GraveyardZone.Count(p => p is Weapon)}");
    }

    // 场外的牌被销毁（手牌里、牌库里）：各算一次。
    private static void CardsDestroyedOffTheBoard()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Raptor);
        var inHand = MechanicProof.InHand(player, Raptor);
        var inDeck = player.DeckZone.TopCard;
        Generic.DestroyCardBlock(player, inHand);
        Generic.DestroyCardBlock(player, inDeck);
        Check(Destroyed(player) == 2 && inHand.Zone == player.GraveyardZone && inDeck.Zone == player.GraveyardZone,
            "a card destroyed in the hand or in the deck is a destroyed card");
        Generic.DestroyCardBlock(foe, foe.DeckZone.TopCard);
        Check(Destroyed(foe) == 1 && Destroyed(player) == 2, "the other player's destroyed card is the other player's count");
    }

    // 手牌满了抽到的牌被烧掉：不算抽牌，算被消灭一次。生成出来的牌挤不进手牌：哪里都不算（没有生成）。
    private static void BurntCards()
    {
        var game = MechanicProof.NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        MechanicProof.SetHand(player, Wisp, Wisp, Wisp, Wisp, Wisp, Wisp, Wisp, Wisp, Wisp, Wisp);
        int drawn = Drawn(player), destroyed = Destroyed(player);
        MechanicProof.EndTurn(player);
        MechanicProof.EndTurn(foe);
        Check(player.HandZone.Count == 10 && Drawn(player) == drawn && Destroyed(player) == destroyed + 1,
            $"a card drawn on a full hand is not a draw but one destroyed card: hand {player.HandZone.Count}, draws {Drawn(player) - drawn}, destroyed {Destroyed(player) - destroyed}");
        Check(!Generic.AddHand(player, Entity.FromCard(player, Cards.FromId(Wisp))) && Drawn(player) == drawn && Destroyed(player) == destroyed + 1,
            "a generated card that finds the hand full was not generated and counts nowhere");
    }

    private static void LeavingAnyOtherWayIsNotDestroyed()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var minion = LeagueCardsProof.Summon(player, Raptor);
        Generic.RemoveMinionFromGame(minion);
        MechanicProof.SetHand(player, Raptor);
        Generic.DiscardBlock(player, MechanicProof.InHand(player, Raptor));
        Check(Destroyed(player) == 0, "a minion removed from the game and a card discarded are not destroyed cards");
    }

    private static void Equip(Controller player)
    {
        MechanicProof.SetHand(player, Sphere);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Sphere));
        Check(player.Hero.Weapon?.Card.Id == Sphere, "the weapon is equipped");
    }

    private static int Drawn(Controller player) => GameCountersRules.Of(player, GameCountersRules.Drawn);
    private static int Played(Controller player) => GameCountersRules.Of(player, GameCountersRules.Played);
    private static int Destroyed(Controller player) => GameCountersRules.Of(player, GameCountersRules.Destroyed);
    private static int Total(Controller player) => Drawn(player) + Played(player) + Destroyed(player);

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
