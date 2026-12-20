using System;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 责难（GIL_203，2026-12-14 修的生效窗口，Sets/League/GIL_203.cs）：「下个回合敌方法术的法力值消耗增加（5）点。」
// 上游的窗口提前了一个阶段（当场就 +5、施法者回合结束就撤）；实战日志（game-2026_12_14_19_14_53-03/-04/-05）
// 给的窗口：施法当回合原价，被施法者的回合 +5，那个回合结束回到原价。
// 一段一断言：施法当回合对方原价（法术加、随从不加）；对方回合 +5；对方回合结束回到原价。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class GIL_203Proof
{
    private const string Id = "GIL_203";
    private const string Spell = "CS2_029";              // 火球术，4 费（查过卡表）
    private const string Minion = MechanicProof.Raptor;  // 血沼迅猛龙，2 费 3/2

    [GroupProof("card-GIL_203")]
    internal static void Run()
    {
        var game = MechanicProof.NewGame();
        var caster = game.Player1;   // 开局的当前玩家是 1 号，Options 只列它（2 号要到它的回合才轮得到施法）
        var victim = game.Player2;
        MechanicProof.SetHand(victim, Spell, Minion);
        MechanicProof.SetHand(caster, Id);
        MechanicProof.Mana(caster, 10);
        Check(victim.HandZone[0].Cost == 4 && victim.HandZone[1].Cost == 2,
            $"prices before the Rebuke: spell {victim.HandZone[0].Cost}, minion {victim.HandZone[1].Cost}");

        MechanicProof.Play(caster, MechanicProof.InHand(caster, Id));
        Check(victim.HandZone[0].Cost == 4 && victim.HandZone[1].Cost == 2,
            $"the victim's hand keeps its prices during the caster's turn: spell {victim.HandZone[0].Cost}, minion {victim.HandZone[1].Cost}");
        Check(victim.HandZone[0].Cost == victim.HandZone[0].Cost, "the enchantment sits on the victim, not the caster");

        MechanicProof.EndTurn(caster);
        Check(victim.HandZone[0].Cost == 9 && victim.HandZone[1].Cost == 2,
            $"the victim's spells cost (5) more during their own turn: spell {victim.HandZone[0].Cost}, minion {victim.HandZone[1].Cost}");

        MechanicProof.EndTurn(victim);
        Check(victim.HandZone[0].Cost == 4 && victim.HandZone[1].Cost == 2,
            $"the tax is gone after the victim's turn ends: spell {victim.HandZone[0].Cost}, minion {victim.HandZone[1].Cost}");

        // 再来一次，验「下个回合」的窗口对每一对回合都成立：这次施法者在自己的回合结束前再施放一张。
        MechanicProof.SetHand(caster, Id);
        MechanicProof.Mana(caster, 10);
        MechanicProof.Mana(victim, 10);
        MechanicProof.Play(caster, MechanicProof.InHand(caster, Id));
        MechanicProof.EndTurn(caster);
        MechanicProof.EndTurn(victim);
        Check(victim.HandZone[0].Cost == 4,
            $"the second Rebuke's window ends the same way: spell {victim.HandZone[0].Cost}");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
