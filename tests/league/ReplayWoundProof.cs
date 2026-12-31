// 还原同格复制和全场伤害时，验证受伤条件和同名技能实体。
using LeagueSim;
using static MechanicProof;

internal static class ReplayWoundProof
{
    [GroupProof("replay-wound")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "REV_015");
        var action = new StepInfo { Actor = 1, Block = "ATTACK", Source = new() { Card = "REV_015", Pos = 1 },
            Target = new() { Kind = "MINION" }, State = ReplayCapture.CaptureState(game) };
        var record = new ReplayRecord { LocalPlayer = 1, Steps = new() { action } };
        var board = ReplayCapture.CaptureState(game).P1.Board;
        board[0].Card = "BE_017";
        board[0].Attack = board[0].Health = 2;
        ReplayResync.ResyncBoard(player, 1, board, null, record, 0);
        Check(player.BoardZone[0].Damage == 0 && player.BoardZone[0].BaseHealth == 2, "an undamaged 2/2 is not a wounded 5/7");
        var first = player.BoardZone[0];
        var second = LeagueCardsProof.Summon(player, "BE_017");
        action.State = ReplayCapture.CaptureState(game);
        board = ReplayCapture.CaptureState(game).P1.Board;
        board.Add(new() { Card = Raptor, Kind = "MINION", Attack = 3, Health = 2 });
        ReplayResync.ResyncBoard(player, 1, board, null, record, 0);
        Check(player.BoardZone[0] == first && player.BoardZone[1] == second, "stable slots preserve both separate ability ledgers");
        action.State = ReplayCapture.CaptureState(game);
        action.State.P1.Board[2].Health = 5;
        board[0].Health--;
        board[1].Health--;
        board[2].Health = 4;
        board.Add(new() { Card = Wisp, Kind = "MINION", Attack = 1, Health = 1 });
        ReplayResync.ResyncBoard(player, 1, board, null, record, 0);
        Check(player.BoardZone[2].Health == 4 && player.BoardZone[2].Damage == 1, "a buffed body still took the group hit");

        var giantGame = NewGame();
        var owner = giantGame.Player1;
        LeagueCardsProof.Summon(owner, "TSC_962");
        var part = owner.BoardZone[1];
        var state = ReplayCapture.CaptureState(giantGame);
        state.P1.Board[1].Exhausted = false;
        var choice = new StepInfo { Actor = 1, Kind = "choice", State = state, Turn = giantGame.Turn };
        var hidden = new ReplayRecord { LocalPlayer = 1, Steps = new() { choice } };
        ReplayResync.ResyncBoard(owner, 1, state.P1.Board, null, hidden, 0);
        Check(part.IsExhausted && !part.CanAttack, "choice resync does not grant an appendage a free attack");
    }
}
