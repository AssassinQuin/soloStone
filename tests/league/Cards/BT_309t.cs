// 终极坎雷萨德从所有友方恶魔死亡事件中抽取，保留同名死亡次数。
using System.Linq;
using static MechanicProof;

internal static class KanrethadPrimeProof
{
    [GroupProof("card-BT_309t")]
    internal static void Run()
    {
        const string prime = "BT_309t", early = "CAP_400t2t", twin = "YOP_004", late = "CS3_002t";
        var game = NewGame();
        var player = game.Player1;
        Damage(game, LeagueCardsProof.Summon(game.Player2, "EX1_319"), 99);
        foreach (string id in new[] { early, twin, twin, late, Raptor })
            Damage(game, LeagueCardsProof.Summon(player, id), 99);
        SetHand(player, prime);
        Mana(player, 8);

        bool sawEarlyPair = false, sawLate = false;
        for (int seed = 1; seed <= 32; seed++)
        {
            var owner = game.CloneForSimulation(seed).Player1;
            Play(owner, InHand(owner, prime));
            var summons = owner.BoardZone.Where(m => m.Card.Id != prime).Select(m => m.Card.Id).ToList();
            Check(summons.Count == 3 && summons.All(id => id == early || id == twin || id == late),
                "only friendly demons are eligible");
            int pairs = summons.Count(id => id == twin);
            Check(pairs <= 2 && summons.Count(id => id == early) <= 1 && summons.Count(id => id == late) <= 1,
                "each death is sampled at most once");
            sawEarlyPair |= pairs == 2 && summons.Contains(early);
            sawLate |= summons.Contains(late);
        }
        Check(sawEarlyPair && sawLate, "older deaths and duplicate demons can displace the latest death");
    }
}
