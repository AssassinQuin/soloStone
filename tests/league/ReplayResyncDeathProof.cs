// 重演校正把记录里已死的随从移出战场时补写死亡事实：恩佐斯的大军（BE_017t5）按死亡历史能复活它。
using System.Linq;
using LeagueSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class ReplayResyncDeathProof
{
    [GroupProof("replay-resync-death")]
    internal static void Run()
    {
        var game = NewGame();
        var p = game.Player1;
        var boar = LeagueCardsProof.Summon(p, "UNG_830");
        var nzoth = LeagueCardsProof.Summon(p, "BE_017");
        Mana(p, 10);
        // 记录的形状：引擎比记录多一只野猪（记录这一步之后棋盘上没有它）。校正把它移出时登记死亡——
        // 走引擎 Facts.Died 的同一条路，读历史的牌才认它。
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new()
        {
            new StepInfo { Actor = 1, Turn = game.Turn, Kind = "option", State = ReplayCapture.CaptureState(game) }
        } };
        var want = new System.Collections.Generic.List<MinionState>
        {
            new() { Card = "BE_017", Kind = "MINION", Attack = nzoth.AttackDamage, Health = nzoth.Health }
        };
        var report = new ReplayReport();
        ReplayResync.ResyncBoard(p, 1, want, report, record, 0);
        Check(p.BoardZone.Count == 1 && p.BoardZone[0] == nzoth,
            "the resync removed the minion the record does not have and kept the one it does");
        Check(game.HistoryFacts.Query.Deaths().Any(death => death.ControllerId == p.Id && death.DefinitionKnown
            && death.Definition.ReadDefinition().Deathrattle && death.EntityId == boar.Id),
            "the removal wrote a death fact (controller and deathrattle definition) the history readers can see");

        Check(OldGodRules.Activate(p, nzoth), "activate the Old God");
        var army = Runner.Legal(game).OfType<ChooseTask>().First(offer =>
            offer.Choices.Count == 1 && game.IdEntityDic[offer.Choices[0]].Card.Id == "BE_017t5");
        Check(Runner.Act(game, army), "answer the army branch");
        Check(p.BoardZone.Any(m => m.Card.Id == "UNG_830"),
            "Army of N'Zoth resurrects the minion the resync registered: "
            + string.Join(",", p.BoardZone.Select(m => m.Card.Id)));
    }
}
