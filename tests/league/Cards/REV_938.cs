using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 暗影之门（REV_938，引擎文件 Sets/League/REV_938.cs）：1 费法术。「抽一张法术牌。注能（2）：将它的一张临时复制置入你的手牌。」
// 按卡面文本钉住两个版本的效果；注能本身的规则（怎么数、什么时候变）在 InfuseProof。
internal static class REV_938Proof
{
    private const string Id = "REV_938";
    private const string Infused = "REV_938t";

    [GroupProof("card-REV_938")]
    internal static void Run()
    {
        Card card = Cards.FromId(Id);
        Check(card.Implemented && Cards.FromId(Infused).Implemented, "the card and its Infused version have a behaviour");
        Check(EffectModules.LeagueVersions.Count(entry => entry.Id == Id) == 1 && EffectModules.LeagueVersions.Count(entry => entry.Id == Infused) == 1,
            "both versions are registered exactly once");
        Check(card.Cost == 1 && card.Type == CardType.SPELL && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2
            && card.HandProgress?.TargetId == Infused && card.HandProgress.Initial == 2,
            $"1 mana spell that is Infused after 2 friendly deaths into {Infused}: {card.Cost} mana, {card[GameTag.TAG_SCRIPT_DATA_NUM_1]}");
        NotInfusedDrawsOneSpell();
        InfusedAddsATemporaryCopy();
        InfusedWithAFullHand();
    }

    private static void NotInfusedDrawsOneSpell()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_027", "CS2_231");       // 从下往上：镜像、小精灵
        LeagueCardsProof.SetHand(game, player, Id);
        int deck = player.DeckZone.Count;
        LeagueCardsProof.Play(game, Id);
        Check(Hand(player).SequenceEqual(new[] { "CS2_027" }) && player.DeckZone.Count == deck - 1,
            $"not Infused it draws the spell from under the top card and nothing else: hand [{string.Join(',', Hand(player))}]");
    }

    // 已注能：抽一张法术牌，再把它的一张临时复制放进手牌；复制在回合结束时离手，抽到的那张留着。
    private static void InfusedAddsATemporaryCopy()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_027", "CS2_231");
        LeagueCardsProof.SetHand(game, player, Id);
        Infuse(game, player);
        LeagueCardsProof.Play(game, Infused);
        string[] hand = Hand(player);
        Check(hand.SequenceEqual(new[] { "CS2_027", "CS2_027" }), $"Infused it draws the spell and adds a copy: hand [{string.Join(',', hand)}]");
        var drawn = player.HandZone.First(c => c.Card.Id == "CS2_027");
        var copy = player.HandZone.Last(c => c.Card.Id == "CS2_027");
        Check(drawn[TemporaryRules.Temporary] == 0 && copy[TemporaryRules.Temporary] != 0,
            $"only the copy is Temporary: drawn {drawn[TemporaryRules.Temporary]}, copy {copy[TemporaryRules.Temporary]}");
        Check(player.Game.Process(EndTurnTask.Any(player)), "end turn is accepted");
        Check(Hand(player).SequenceEqual(new[] { "CS2_027" }) && player.HandZone.Single()[TemporaryRules.Temporary] == 0,
            $"the Temporary copy is gone at the end of the turn, the drawn spell stays: hand [{string.Join(',', Hand(player))}]");
    }

    // 手牌满了：抽到的法术进手牌，复制被烧掉。
    private static void InfusedWithAFullHand()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.PutOnTop(player, "CS2_027");
        LeagueCardsProof.SetHand(game, player, Id);
        Infuse(game, player);
        foreach (var wisp in Enumerable.Repeat(Cards.FromId("CS2_231"), 9))
            Generic.AddHandPhase(player, Entity.FromCard(player, wisp));
        Check(player.HandZone.Count == 10, $"the hand is full: {player.HandZone.Count}");
        int burnt = player.GraveyardZone.Count;
        LeagueCardsProof.Play(game, Infused);
        Check(player.HandZone.Count == 10 && player.HandZone.Count(c => c.Card.Id == "CS2_027") == 1
            && player.GraveyardZone.Count == burnt + 2 && player.GraveyardZone.Any(c => c.Card.Id == "CS2_027"),
            $"from a full hand the drawn spell fits and the copy is burnt (the played spell is the other graveyard card): hand {player.HandZone.Count}, "
            + $"spells in hand {player.HandZone.Count(c => c.Card.Id == "CS2_027")}, graveyard {player.GraveyardZone.Count} was {burnt}");
    }

    private static void Check(bool condition, string message) => Proof.Check(condition, message);
    private static Game NewGame() => LeagueCardsProof.NewGame(true, Enumerable.Repeat(Cards.FromId("CS2_231"), 20), Enumerable.Repeat(Cards.FromId("CS2_231"), 20));
    private static string[] Hand(Controller player) => player.HandZone.Select(c => c.Card.Id).ToArray();
    private static void Infuse(Game game, Controller player)
    {
        for (int i = 0; i < 2; i++)
        {
            var minion = LeagueCardsProof.Summon(player, "CS2_231");
            minion.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }
        Check(Hand(player).SequenceEqual(new[] { Infused }), $"two friendly deaths turn it into the Infused card: hand [{string.Join(',', Hand(player))}]");
    }
}
