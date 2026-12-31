// 缚链者拉兹（CFM_020）按当前牌库判断，另验匿名牌库下的单次付价证据。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class RazaTheChainedProof
{
    private const string Id = "CFM_020", Frost = "WW_0700p2";

    [GroupProof("card-CFM_020")]
    internal static void Run()
    {
        Registered(Id, "CFM_020e");
        var distinct = Cards.All.Where(c => c.Collectible && c.Type == CardType.MINION && c.Set == CardSet.EXPERT1)
            .DistinctBy(c => c.Identity).OrderBy(c => c.AssetId).Take(30).ToList();
        var player = NewGame(distinct, Deck()).Player1;
        HeroPower(player, Frost);
        SetHand(player, Id);
        Mana(player, 5);
        Play(player, InHand(player, Id));
        Check(player.Hero.HeroPower.Cost == 0 && player.Options().OfType<HeroPowerTask>().Any(),
            "a singleton deck allows a free hero power with no mana left");

        var game = NewGame(Enumerable.Repeat(DeckScripting.FillerCard(), 30), Deck());
        player = game.Player1;
        HeroPower(player, Frost);
        SetHand(player, Id);
        Mana(player, 5);
        Play(player, InHand(player, Id));
        Check(player.Hero.HeroPower.Cost == 2 && !player.Options().OfType<HeroPowerTask>().Any(),
            "duplicates prevent the discount");
        var play = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "block", Block = "PLAY",
            Source = new() { Zone = "HAND", Card = Id, Kind = "MINION", Player = 1 } };
        var use = new StepInfo { Actor = 1, Turn = game.Turn, Kind = "block", Block = "PLAY",
            Source = new() { Zone = "PLAY", Card = Frost, Kind = "HERO_POWER", Player = 1 },
            Target = new() { Zone = "PLAY", Card = game.Player2.Hero.Card.Id, Kind = "HERO", Player = 2 },
            State = ReplayCapture.CaptureState(game) };
        var clone = game.CloneExact();
        CostRules.AddNextHeroPowerRule(clone.Player1, setCost: 0, expiryTurn: clone.Turn);
        var power = clone.Player1.Options().OfType<HeroPowerTask>().First(t => t.Target == clone.Player2.Hero);
        Check(clone.Process(power), "reference free power resolves");
        var record = new ReplayRecord { LocalPlayer = 2, Steps = new() { play, use }, Final = ReplayCapture.CaptureState(clone) };
        var report = new ReplayReport();
        record.Source = new SourceInfo { Session = "solostone" };
        ReplaySubstitute.EnsureHandCard(game, record, 1, report);
        Check(report.Retries.Count == 0, "engine games do not infer a hidden discount");
        record.Source = null;
        record.Final.P1.ManaLeft = 1;
        ReplaySubstitute.EnsureHandCard(game, record, 1, report);
        Check(report.Retries.Count == 0, "inconsistent mana cannot justify a free power");
        record.Final.P1.ManaLeft = 0;
        ReplaySubstitute.EnsureHandCard(game, record, 1, report);
        Check(report.RetriedSteps.Contains(2) && report.Retries.Count == 1 && player.Options().OfType<HeroPowerTask>().Any(),
            "only the exact visible outcome justifies a single free power");
    }
}
