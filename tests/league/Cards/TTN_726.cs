using SabberStoneCore.Model.Entities;
using static MechanicProof;

// 焦油飞溅（TTN_726）：通过受伤结算验证双方随从的回合效果。
internal static class TTN_726Proof
{
    private const string TarSlick = "TTN_726";

    [GroupProof("card-TTN_726")]
    internal static void CardProof()
    {
        Registered(TarSlick, "TTN_726e");
        Run();
    }

    [GroupProof("audit-tar")]
    internal static void Run()
    {
        CheckScope();
        CheckCloneAndExpiry();
    }

    private static void CheckScope()
    {
        var game = NewGame();
        var player = game.CurrentPlayer;
        var existing = LeagueCardsProof.Summon(player, Ogre);
        Mana(player, 10);
        SetHand(player, TarSlick);
        Play(player, InHand(player, TarSlick), existing);
        Check(existing.Damage == 2, "the spell's own minion hit is doubled");

        var friendly = LeagueCardsProof.Summon(player, Ogre);
        var enemy = LeagueCardsProof.Summon(player.Opponent, Ogre);
        Damage(game, friendly, 1);
        Damage(game, enemy, 1);
        Check(friendly.Damage == 2 && enemy.Damage == 2, "new minions on both sides take double damage");

        existing.Silence();
        Damage(game, existing, 1);
        Check(existing.IsSilenced && existing.Damage == 4, "silencing a minion leaves the turn effect active");

        Damage(game, player.Hero, 1);
        Damage(game, player.Opponent.Hero, 1);
        Check(player.Hero.Health == 29 && player.Opponent.Hero.Health == 29, "neither hero takes double damage");
    }

    private static void CheckCloneAndExpiry()
    {
        var game = NewGame();
        var player = game.CurrentPlayer;
        var originalMinion = LeagueCardsProof.Summon(player.Opponent, Ogre);
        Mana(player, 10);
        SetHand(player, TarSlick);
        Play(player, InHand(player, TarSlick), player.Opponent.Hero);

        var clone = game.CloneExact();
        var clonedMinion = (Minion)clone.IdEntityDic[originalMinion.Id];
        SetHand(clone.CurrentPlayer, TarSlick);
        Play(clone.CurrentPlayer, InHand(clone.CurrentPlayer, TarSlick), clone.CurrentPlayer.Opponent.Hero);
        Damage(clone, clonedMinion, 1);
        Damage(game, originalMinion, 1);
        Check(clonedMinion.Damage == 4 && originalMinion.Damage == 2, "the clone inherits the first cast and stacks its second cast independently");

        EndTurn(clone.CurrentPlayer);
        Damage(clone, clonedMinion, 1);
        Damage(game, originalMinion, 1);
        Check(clonedMinion.Damage == 5 && originalMinion.Damage == 4, "ending the clone's turn clears both stacks in that clone");

        EndTurn(player);
        Damage(game, originalMinion, 1);
        var fresh = LeagueCardsProof.Summon(game.CurrentPlayer, Ogre);
        Damage(game, fresh, 1);
        Check(originalMinion.Damage == 5 && fresh.Damage == 1, "the next turn deals normal damage to existing and new minions");
    }
}
