// 海加尔山之战（WON_041t2）只强化施法者的随从。
using static MechanicProof;

internal static class WON_041t2Proof
{
    [GroupProof("card-WON_041t2", "audit-missing")]
    internal static void Run()
    {
        const string id = "WON_041t2";
        Registered(id);
        var player = NewGame().Player1;
        SetHand(player);
        var first = LeagueCardsProof.Summon(player, Wisp);
        var second = LeagueCardsProof.Summon(player, Golem);
        var enemy = LeagueCardsProof.Summon(player.Opponent, Golem);
        WON_041Proof.DrawEpoch(player, id);
        Check(first.AttackDamage == 3 && first.Health == 3 && second.AttackDamage == 9 && second.Health == 9
            && enemy.AttackDamage == 7 && enemy.Health == 7, "only the caster's minions gain +2/+2");
    }
}
