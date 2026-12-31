// 重甲暴徒在攻击伤害前保护己方英雄，不响应对方英雄的攻击。
using System.Linq;
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class ArmoredGoonProof
{
    [GroupProof("card-ULD_709")]
    internal static void Run()
    {
        var game = NewGame();
        var me = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(me, "ULD_709");
        LeagueCardsProof.Summon(foe, "ULD_709");
        var target = LeagueCardsProof.Summon(foe, Raptor);
        me.Hero.AttackDamage = 1;
        var attack = me.Options().Single(t => t.PlayerTaskType == PlayerTaskType.HERO_ATTACK && t.Target == target);
        Check(game.Process(attack) && me.Hero.Damage == 0 && me.Hero.Armor == 2 && foe.Hero.Armor == 0,
            "five armor before three retaliation damage, only for the attacker");
    }
}
