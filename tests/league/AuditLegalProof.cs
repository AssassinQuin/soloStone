using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// 亮石旋岩虫（DEEP_024）即使不能上场，也可能在手中锻造。重演要列出这一项。
internal static class AuditLegalProof
{
    [GroupProof("audit-legal")]
    internal static void Run()
    {
        ForgeOnly(2, 0);
        ForgeOnly(6, Game.MAX_MINIONS_ON_BOARD);
    }

    private static void ForgeOnly(int mana, int occupied)
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.SetHand(player, "DEEP_024");
        var card = MechanicProof.InHand(player, "DEEP_024");
        for (int i = 0; i < occupied; i++) LeagueCardsProof.Summon(player, "CS2_168");

        MechanicProof.Mana(player, 1);
        var poor = Runner.Legal(game);
        MechanicProof.Check(!poor.Any(t => t.Source == card)
            && !ReplayCapture.LegalSignature(poor).Any(row => row[1] == "DEEP_024"),
            "one mana does not allow forging or playing");

        MechanicProof.Mana(player, mana);
        var legal = Runner.Legal(game);
        var forge = legal.Single(t => t.Source == card);
        MechanicProof.Check(forge is HandActionTask && !legal.OfType<PlayCardTask>().Any(t => t.Source == card),
            $"only the hand action is legal with {mana} mana and {occupied} occupied slots");
        var signature = ReplayCapture.LegalSignature(legal);
        MechanicProof.Check(signature.Count(row => row[0] == "MINION" && row[1] == "DEEP_024") == 1,
            $"the legal signature must include the forge with {mana} mana and {occupied} occupied slots");
        MechanicProof.Check(Runner.Act(game, forge) && player.RemainingMana == mana - 2
            && MechanicProof.InHand(player, "DEEP_024t").Id == card.Id && player.BoardZone.Count == occupied
            && !Runner.Legal(game).OfType<HandActionTask>().Any(),
            "forging changes the hand card once, consumes two mana and no board slot");
    }
}
