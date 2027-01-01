// 暗影投弹手 的行为证明。
using static MechanicProof;

// 暗影投弹手（WON_062）：验证战吼作用于双方英雄并遵守护甲及免疫规则。
internal static class WON_062Proof
{
    private const string Id = "WON_062";

    [GroupProof("card-WON_062", "audit-missing")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        var opponent = game.Player2;
        var bystander = LeagueCardsProof.Summon(opponent, Golem);
        int friendlyHealth = player.Hero.Health;
        int enemyHealth = opponent.Hero.Health;
        Armor(player, 2);

        SetHand(player, Id, Id);
        Mana(player, 2);
        Play(player, player.HandZone[0]);
        Check(player.Hero.Armor == 0 && player.Hero.Health == friendlyHealth - 1,
            "the friendly hero takes 3 damage with 2 absorbed by armor");
        Check(opponent.Hero.Health == enemyHealth - 3 && bystander.Health == 7,
            "the opposing hero takes 3 damage and the opposing minion is untouched");

        opponent.Hero.IsImmune = true;
        Play(player, InHand(player, Id));
        Check(player.Hero.Health == friendlyHealth - 4 && opponent.Hero.Health == enemyHealth - 3,
            "an immune opposing hero does not prevent the friendly hero from taking damage");
        Registered(Id);
    }
}
