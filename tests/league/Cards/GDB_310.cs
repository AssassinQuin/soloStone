using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 虚灵神谕者（GDB_310，引擎文件 Sets/League/GDB_310.cs）：3 费 2/3。「法术伤害 +1。法术迸发：抽两张法术牌。」
// 按卡面文本钉住数值和两个效果；法术迸发本身的规则（只触发一次、什么时候触发）在 SpellburstProof。
internal static class GDB_310Proof
{
    private const string Id = "GDB_310";

    [GroupProof("card-GDB_310")]
    internal static void Run()
    {
        Card card = Cards.FromId(Id);
        Check(card.Implemented, "the card has a behaviour");
        Check(EffectModules.LeagueVersions.Count(entry => entry.Id == Id) == 1, "the card is registered exactly once");
        Check(card.Cost == 3 && card[GameTag.ATK] == 2 && card[GameTag.HEALTH] == 3,
            $"3 mana 2/3: {card.Cost} mana, {card[GameTag.ATK]}/{card[GameTag.HEALTH]}");
        Check(card[GameTag.SPELLPOWER] == 1 && card[SpellburstRules.Tag] == 1, "Spell Damage +1 with Spellburst");
        SpellDamage();
        DrawsTwoSpells();
        OneSpellLeft();
    }

    // 法术伤害 +1：它在场时火球打 7。这一发火球也是法术：牌库里没有法术牌，法术迸发抽不到东西。
    private static void SpellDamage()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        LeagueCardsProof.SetHand(game, player, Id, "CS2_029");
        LeagueCardsProof.Play(game, Id);
        int health = opponent.Hero.Health;
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "CS2_029", opponent.Hero.Id);
        Check(opponent.Hero.Health == health - 7, $"Fireball deals 7 with the Oracle up: enemy hero {opponent.Hero.Health} was {health}");
        Check(Hand(player).Length == 0 && player.DeckZone.Count == deck,
            $"with no spell in the deck the Spellburst draws nothing: hand [{string.Join(',', Hand(player))}], deck {player.DeckZone.Count} was {deck}");
    }

    // 抽两张法术牌：只抽法术牌，牌库顶的小精灵不动。
    private static void DrawsTwoSpells()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_027", "CS2_023", "CS2_231");   // 从下往上：镜像、奥术智慧、小精灵
        LeagueCardsProof.SetHand(game, player, Id, "GAME_005");
        LeagueCardsProof.Play(game, Id);
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "GAME_005");
        string[] hand = Hand(player);
        Check(hand.Length == 2 && hand.Contains("CS2_027") && hand.Contains("CS2_023") && player.DeckZone.Count == deck - 2,
            $"the Spellburst draws the two spells from under the top card: hand [{string.Join(',', hand)}], deck {player.DeckZone.Count} was {deck}");
    }

    private static void OneSpellLeft()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_027");
        LeagueCardsProof.SetHand(game, player, Id, "GAME_005");
        int health = player.Hero.Health;
        LeagueCardsProof.Play(game, Id);
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, "GAME_005");
        Check(Hand(player).SequenceEqual(new[] { "CS2_027" }) && player.DeckZone.Count == deck - 1 && player.Hero.Health == health,
            $"with one spell in the deck it draws that one and stops, no fatigue: hand [{string.Join(',', Hand(player))}], deck {player.DeckZone.Count} was {deck}");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_231"), 20), Enumerable.Repeat(Cards.FromId("CS2_231"), 20));
    private static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
}
