using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 星际研究者（GDB_728，引擎文件 Sets/League/GDB_728.cs）：2 费 2/2 德莱尼。「战吼，法术迸发：抽一张圣契。」
// 按卡面文本钉住数值和两个效果；法术迸发本身的规则（只触发一次、什么时候触发）在 SpellburstProof。
internal static class GDB_728Proof
{
    private const string Id = "GDB_728";
    private static readonly string[] Librams = { "BT_011", "BT_024", "BT_025", "GDB_137", "GDB_138", "GDB_139", "YOP_011" };

    [GroupProof("card-GDB_728")]
    internal static void Run()
    {
        Card card = Cards.FromId(Id);
        Check(card.Implemented, "the card has a behaviour");
        Check(EffectModules.LeagueVersions.Count(entry => entry.Id == Id) == 1, "the card is registered exactly once");
        Check(card.Cost == 2 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 2,
            $"2 mana 2/2: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card.IsRace(Race.DRAENEI) && card[GameTag.BATTLECRY] == 1 && card[SpellburstRules.Tag] == 1,
            "a Draenei with Battlecry and Spellburst");
        BattlecryAndSpellburst();
        NoLibramInDeck();
    }

    // 战吼和法术迸发各抽一张圣契：牌库顶的小精灵不动，圣契从它下面抽。
    private static void BattlecryAndSpellburst()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "BT_025", "GDB_137", "CS2_231");   // 从下往上：智慧圣契、明澈圣契、小精灵
        LeagueCardsProof.SetHand(game, player, Id, "GAME_005");
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, Id);
        string[] hand = Hand(player);
        Check(hand.Length == 2 && Librams.Contains(hand[1]) && player.DeckZone.Count == deck - 1,
            $"the battlecry draws a Libram from under the top card: hand [{string.Join(',', hand)}], deck {player.DeckZone.Count} was {deck}");

        deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "GAME_005");
        hand = Hand(player);
        Check(hand.Length == 2 && Librams.Contains(hand[0]) && Librams.Contains(hand[1]) && player.DeckZone.Count == deck - 1,
            $"the Spellburst draws the other Libram after the Coin: hand [{string.Join(',', hand)}], deck {player.DeckZone.Count} was {deck}");
    }

    private static void NoLibramInDeck()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Id, "GAME_005");
        int deck = player.DeckZone.Count;
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, Id);
        LeagueCardsProof.Play(game, "GAME_005");
        Check(Hand(player).Length == 0 && player.DeckZone.Count == deck && player.Hero.Health == health,
            $"with no Libram in the deck neither effect draws anything and nothing is fatigue: hand [{string.Join(',', Hand(player))}], "
            + $"deck {player.DeckZone.Count} was {deck}, hero {player.Hero.Health} was {health}");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_231"), 20), Enumerable.Repeat(Cards.FromId("CS2_231"), 20));
    private static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
}
