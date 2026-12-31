using System.Collections.Generic;
using System.IO;
using LeagueSim;
using SabberStoneCore.Config;
using SabberStoneCore.Model;

// 艾雅，玉莲帮主（JAIL_504）的后手声明在普通先手抽签后生效，不能改变随机流。
internal static class AuditHooksProof
{
    [GroupProof("audit-hooks")]
    internal static void Run()
    {
        foreach (int starter in new[] { -1, 1, 2 })
        foreach (int mask in new[] { 0, 1, 2, 3 })
        {
            List<Card> Deck(int bit) => new() { Cards.FromId((mask & bit) == 0 ? "CS2_168" : "JAIL_504") };
            var game = new Game(new GameConfig {
                Player1Deck = Deck(1), Player2Deck = Deck(2), StartPlayer = starter, RandomSeed = 17,
                Shuffle = false, Logging = false, History = false, WildLeague = true, FormatType = SabberStoneCore.Enums.FormatType.FT_WILD
            });
            var expected = new Util.DeepCloneableRandom(17);
            expected.RestoreState(game.Random.CaptureState());
            int ordinary = starter < 0 ? expected.Next(0, 2) + 1 : starter;
            int first = mask == 1 ? 2 : mask == 2 ? 1 : ordinary;
            game.StartGame(stopBeforeShuffling: true);
            MechanicProof.Check(game.FirstPlayer == (first == 1 ? game.Player1 : game.Player2)
                && game.CurrentPlayer == game.FirstPlayer
                && game.FirstPlayer.Opponent[SabberStoneCore.Enums.GameTag.FIRST_PLAYER] == 0, $"starter {starter}, declarations {mask}");
            MechanicProof.Check(game.Random.DrawCount == expected.DrawCount && game.Random.Next(0, 100000) == expected.Next(0, 100000),
                $"the ordinary draw must occur exactly once for random starts only: {starter}/{mask}");
        }
        string core = File.ReadAllText(DeckList.FindFile("engine/SabberStoneCore/src/Model/Game.cs"));
        MechanicProof.Check(!core.Contains("CardSets.Client.Sets."), "game lifecycle must not call individual card classes");
        MechanicProof.Check(!core.Contains("AyaLotusKingpin"), "the game must not depend on a particular starter card");
    }
}
