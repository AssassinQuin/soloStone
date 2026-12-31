// 冲锋（CS2_103）应允许刚入场的友方随从立即攻击英雄。
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class ChargeEnchantmentProof
{
    [GroupProof("card-CS2_103e2")]
    internal static void Run()
    {
        var game = NewGame();
        var player = game.Player1;
        SetHand(player, "CS2_103");
        Mana(player, 3);
        var minion = LeagueCardsProof.Summon(player, "CS2_172");
        var hero = game.Player2.Hero;
        int attack = minion.AttackDamage, health = hero.Health;
        Check(Find(player, PlayerTaskType.MINION_ATTACK, minion, hero) == null, "summoning sickness before Charge");
        Play(player, InHand(player, "CS2_103"), minion);
        Check(minion.HasCharge && minion.AttackDamage == attack + 2, "Charge grants +2 attack and Charge");
        var hit = Find(player, PlayerTaskType.MINION_ATTACK, minion, hero);
        Check(hit != null && game.Process(hit) && hero.Health == health - attack - 2, "Charge permits immediate hero damage");
        Check(Find(player, PlayerTaskType.MINION_ATTACK, minion, hero) == null, "Charge gives no second attack");
    }
}
