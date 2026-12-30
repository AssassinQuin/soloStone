// 坠落的伊利达雷。
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

// 坠落的伊利达雷（VAC_926t）入场后应立即具备攻击敌方英雄的合法动作。
internal static class FallingIllidariProof
{
    [GroupProof("card-VAC_926t")]
    internal static void Run()
    {
        const string id = "VAC_926t";
        MechanicProof.Registered(id);
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var pirate = LeagueCardsProof.Summon(player, id);
        Proof.Check(pirate.Card.AssetId == 107830 && pirate.Card.Cost == 1
            && pirate.AttackDamage == 1 && pirate.Health == 1 && pirate.IsRace(Race.PIRATE)
            && pirate.HasCharge && !pirate.IsRush, "Falling Illidari is a 1-mana 1/1 Charge Pirate");

        var enemy = player.Opponent.Hero;
        int health = enemy.Health;
        var attack = player.Options().SingleOrDefault(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK
            && t.Source?.Id == pirate.Id && t.Target?.Id == enemy.Id);
        Proof.Check(attack != null && game.Process(attack) && enemy.Health == health - 1,
            "Falling Illidari can hit the enemy hero immediately after being summoned");
    }
}
