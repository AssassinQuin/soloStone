using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 困窘的机械师（GDB_463，引擎文件 Sets/League/GDB_463.cs）：2 费 2/1 德莱尼。「圣盾。法术迸发：抽一张德莱尼。」
// 按卡面文本钉住数值和两个效果；法术迸发本身的规则（只触发一次、什么时候触发）在 SpellburstProof。
internal static class GDB_463Proof
{
    private const string Id = "GDB_463";

    [GroupProof("card-GDB_463")]
    internal static void Run()
    {
        Card card = Cards.FromId(Id);
        Check(card.Implemented, "the card has a behaviour");
        Check(EffectModules.LeagueVersions.Count(entry => entry.Id == Id) == 1, "the card is registered exactly once");
        Check(card.Cost == 2 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 1,
            $"2 mana 2/1: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.DIVINE_SHIELD] == 1 && card[SpellburstRules.Tag] == 1 && card.IsRace(Race.DRAENEI),
            "a Draenei with Divine Shield and Spellburst");
        ShieldAndSpellburst();
        NoDraeneiInDeck();
    }

    // 圣盾挡住打在它身上的冰霜箭（冻结照样落地）；这一发法术触发法术迸发，抽德莱尼时越过牌库顶的小精灵。
    private static void ShieldAndSpellburst()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "GDB_728", "CS2_231");             // 从下往上：一张德莱尼、小精灵
        LeagueCardsProof.SetHand(game, player, Id, "CS2_024");
        LeagueCardsProof.Play(game, Id);
        var mechanic = player.BoardZone.Single();
        Check(mechanic.HasDivineShield, "it enters with Divine Shield");
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "CS2_024", mechanic.Id);
        Check(mechanic.Health == 1 && !mechanic.HasDivineShield && mechanic[GameTag.FROZEN] == 1,
            $"Divine Shield stops the damage and the freeze still lands: {mechanic.Health} health, shield {mechanic.HasDivineShield}, frozen {mechanic[GameTag.FROZEN]}");
        string[] hand = Hand(player);
        Check(hand.SequenceEqual(new[] { "GDB_728" }) && player.DeckZone.Count == deck - 1,
            $"the Spellburst draws a Draenei from under the top card: hand [{string.Join(',', hand)}], deck {player.DeckZone.Count} was {deck}");
    }

    private static void NoDraeneiInDeck()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.SetHand(game, player, Id, "GAME_005");
        int deck = player.DeckZone.Count;
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, Id);
        LeagueCardsProof.Play(game, "GAME_005");
        Check(Hand(player).Length == 0 && player.DeckZone.Count == deck && player.Hero.Health == health,
            $"with no Draenei in the deck the Spellburst draws nothing and nothing is fatigue: hand [{string.Join(',', Hand(player))}], "
            + $"deck {player.DeckZone.Count} was {deck}, hero {player.Hero.Health} was {health}");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_231"), 20), Enumerable.Repeat(Cards.FromId("CS2_231"), 20));
    private static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
}
