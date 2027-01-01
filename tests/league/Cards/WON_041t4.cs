// 净化斯坦索姆（克罗米衍生）。
using static MechanicProof;

// 净化斯坦索姆（WON_041t4）伤害敌方英雄与随从，保留友方随从。
internal static class WON_041t4Proof
{
    [GroupProof("card-WON_041t4", "audit-missing")]
    internal static void Run()
    {
        const string id = "WON_041t4";
        Registered(id);
        var player = NewGame().Player1;
        SetHand(player);
        var friend = LeagueCardsProof.Summon(player, Golem);
        LeagueCardsProof.Summon(player, "CS2_142");
        var enemy = LeagueCardsProof.Summon(player.Opponent, Golem);
        int health = player.Opponent.Hero.Health;
        WON_041Proof.DrawEpoch(player, id);
        Check(enemy.Health == 4 && player.Opponent.Hero.Health == health - 3 && friend.Health == 7,
            "two damage plus Spell Damage hits all enemies and no friendly minions");
    }
}
