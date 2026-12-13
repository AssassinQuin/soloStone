using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 战吼的一次运行打出了一张带选择的法术，战吼又被触发两次：余下的运行等那张法术答完（Actions/DecisionBattlecry.cs 的
// RunDecisionBattlecries）。样本是酒保鲍勃（Sets/League/BobTheBartender.cs）的「刷新酒馆」加铜须·凯恩·血蹄。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class DecisionPlayWaitProof
{
    private const string Bob = "BG31_BOB", Freeze = "BG31_BOBt", Refresh = "BG31_BOBt3";

    [GroupProof("decision-play-wait")]
    internal static void Run()
    {
        TheSecondRunWaitsForTheSpellsChoice();
        BothRunsCastASpellWithAChoice();
        ACopyOfTheGameCanBeMadeWhileWaiting();
    }

    // 第一次选「刷新酒馆」：它的发现挂着，第二次战吼不开；答完发现，第二次战吼才开；第二次选一个不带选择的绝技，打出收尾。
    private static void TheSecondRunWaitsForTheSpellsChoice()
    {
        var game = NewGame();
        var (player, foe) = (game.Player1, game.Player2);
        var raptor = foe.BoardZone[0];
        PlayBob(game, player);
        int hand = player.HandZone.Count;
        MechanicProof.Answer(game, player, p => p.Card.Id == Refresh);
        Check(MechanicProof.PendingOptions(game, player) == 3, $"the trick's own Discover is open: {MechanicProof.PendingOptions(game, player)} options");
        Check(Generic.HasDecisionPlay(player) && !Generic.HasDecisionSpell(player),
            "the Battlecry's play is still pending, and the trick's choice is a bare one: no decision spell, nothing suspended behind it");
        Check(!game.Resolution.HasSuspendedEffect && game.TaskQueue.IsQuiescent, "nothing is suspended behind the trick's choice");
        Check(player.BoardZone.Any(m => m.Card.Id == Bob), "Bob is on the board while his Battlecry is still being resolved");
        var found = MechanicProof.Answer(game, player);
        Check(found.Card.Type == CardType.MINION && found.Card.Cost == 3 && found.Zone.Type == Zone.HAND,
            $"the discovered 3-Cost minion joins the hand: {found.Card.Id}");
        Check(player.HandZone.Count == hand + 1 && MechanicProof.PendingOptions(game, player) == 4,
            $"then the second run offers the four tricks again: {MechanicProof.PendingOptions(game, player)} options");
        MechanicProof.Answer(game, player, p => p.Card.Id == Freeze);
        Check(!Generic.HasDecisionPlay(player) && !Generic.HasDecisionSpell(player), "the play is finished");
        Check(player.BoardZone.Any(m => m.Card.Id == Bob) && raptor.IsFrozen, "Bob is in play and the second trick froze the enemy minion");
        Check(player.RemainingMana == 7, $"the trick gave its 3 Mana Crystals: {player.RemainingMana} left of 10 after Bob's 6");
    }

    private static void BothRunsCastASpellWithAChoice()
    {
        var game = NewGame();
        var player = game.Player1;
        PlayBob(game, player);
        int hand = player.HandZone.Count;
        for (int run = 1; run <= 2; run++)
        {
            MechanicProof.Answer(game, player, p => p.Card.Id == Refresh);
            Check(MechanicProof.PendingOptions(game, player) == 3 && Generic.HasDecisionPlay(player),
                $"run {run}: the trick's Discover waits under the play: {MechanicProof.PendingOptions(game, player)} options");
            var found = MechanicProof.Answer(game, player);
            Check(found.Card.Cost == 3 && found.Zone.Type == Zone.HAND, $"run {run}: a 3-Cost minion joins the hand: {found.Card.Id}");
        }
        Check(!Generic.HasDecisionPlay(player) && player.HandZone.Count == hand + 2 && player.BoardZone.Any(m => m.Card.Id == Bob),
            $"both runs done: two minions in hand and Bob in play: hand {player.HandZone.Count}, was {hand}");
        Check(player.RemainingMana == 10, $"two tricks gave 6 Mana Crystals, capped at 10: {player.RemainingMana}");
    }

    // 等着的时候模拟器每一步都会复制一局来数合法动作（Runner 的 Legal、Controller.Options）：复制得出来，选择还在。
    private static void ACopyOfTheGameCanBeMadeWhileWaiting()
    {
        var game = NewGame();
        var player = game.Player1;
        PlayBob(game, player);
        MechanicProof.Answer(game, player, p => p.Card.Id == Refresh);
        var copy = game.CloneExact();
        Check(MechanicProof.PendingOptions(copy, copy.Player1) == 3 && Generic.HasDecisionPlay(copy.Player1),
            "a copy of the waiting game keeps the trick's choice and the pending play");
        Check(copy.CurrentPlayer.Options().All(t => t.PlayerTaskType == PlayerTaskType.CHOOSE), "while the choice is open only answers are legal");
        Check(MechanicProof.PendingOptions(game, player) == 3, "the original still waits");
    }

    // 新开一局：一号玩家场上有铜须（战吼触发两次），对面场上一只迅猛龙；法力摆满。
    private static Game NewGame()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        LeagueCardsProof.Summon(player, "LOE_077");
        LeagueCardsProof.Summon(game.Player2, MechanicProof.Raptor);
        game.DeathProcessingAndAuraUpdate();
        Check(player.ExtraBattlecry, "Brann Bronzebeard is in play: Battlecries trigger twice");
        return game;
    }

    private static void PlayBob(Game game, Controller player)
    {
        MechanicProof.SetHand(player, Bob);
        MechanicProof.Mana(player, 10);
        MechanicProof.Play(player, MechanicProof.InHand(player, Bob));
        Check(MechanicProof.PendingOptions(game, player) == 4, $"Bob offers the four tricks: {MechanicProof.PendingOptions(game, player)}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
