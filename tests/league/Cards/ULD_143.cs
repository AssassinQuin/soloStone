// 法老祝福（ULD_143）同时检查目标、附魔和圣盾消耗。
using SabberStoneCore.Tasks.PlayerTasks;
using static MechanicProof;

internal static class PharaohsBlessingProof
{
    [GroupProof("card-ULD_143")]
    internal static void Run()
    {
        Registered("ULD_143", "ULD_143e");
        foreach (bool friendly in new[] { true, false })
        {
            var game = NewGame();
            var p = game.Player1;
            SetHand(p, "ULD_143");
            Mana(p, 10);
            var spell = InHand(p, "ULD_143");
            Check(Finds(p, PlayerTaskType.PLAY_CARD, spell).Length == 0, "no minion, no target");
            var m = ProofScaffold.Summon(friendly ? p : game.Player2, Raptor);
            Play(p, spell, m);
            Check(m.AttackDamage == 7 && m.Health == 6 && m.HasDivineShield && m.HasTaunt, "buff and shield");
            Damage(game, m, 1);
            Check(m.Health == 6 && !m.HasDivineShield && m.HasTaunt, "shield consumed independently");
        }
    }
}
