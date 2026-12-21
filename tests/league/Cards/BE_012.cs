using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;

// 黑暗执事（BE_012，Sets/BE/DarkDeacon.cs）：3 费 3/2 牧师随从，卡面「战吼：如果你在本牌在你手中时施放过
// 暗影法术，选择并触发一项克苏恩的技能。」（cards.en.json 的 BE_012 行，单数、无数值——门槛是一次）。
// 2026-12-21 修触发门槛：旧的按「2 次暗影法术」判就绪；记录真相（2026-12-11 库 game-2026_12_11_22_11_40-02
// 第 37 步，0 基 36）是 BE_012 第 24 步进手、第 35 步吃了一次 BE_223（暗影）施放，第 36 步打出时战吼照样
// 开出技能选择（pick BE_013t1）——门槛钉 1。顺带钉克苏恩的愤怒（BE_013t1）的基础数值 6 点随机分摊：
// 同记录 6 点全在英雄身上；2026-12-19 库 game-2026_12_19_10_50_36-01 第 26 步（0 基 25）6 发 3+3 落在
// 两只狂热者、英雄 0。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class BE_012Proof
{
    private const string Id = "BE_012";
    private const string ShadowSpell = "BE_223";   // 长者之语：撕裂，1 费暗影法术（查过卡表，SHADOW）
    private const string Wrath = "BE_013t1";       // 克苏恩的愤怒，6 点随机分摊

    [GroupProof("card-BE_012")]
    internal static void Run()
    {
        OneShadowSpellOpensTheChoiceAndWrathDealsSix();
        NoShadowSpellKeepsTheBattlecryShut();
        Console.WriteLine("PASS card-BE_012: one shadow spell cast while in hand opens the C'Thun ability choice and"
            + " the triggered Wrath deals exactly 6 to the lone enemy hero; without a shadow spell while in hand the"
            + " battlecry does nothing");
    }

    private static void OneShadowSpellOpensTheChoiceAndWrathDealsSix()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Id, ShadowSpell);
        MechanicProof.Mana(player, 10);

        MechanicProof.Play(player, MechanicProof.InHand(player, ShadowSpell));
        Check(enemy.Hero.Health == 27, $"the shadow spell dealt its 3 to the lone enemy hero: {enemy.Hero.Health}");

        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending != null, "one shadow spell while in hand opens the ability choice (the old threshold of two left it shut)");
        int pick = pending.Options.Select(o => o.EntityId)
            .First(id => game.IdEntityDic[id].Card.Id == Wrath);
        Check(game.TryAnswer(new DecisionAnswer(pending.Id, pending.ControllerId, new[] { pick }), out string error),
            "answering the choice with the Wrath succeeds: " + error);
        Check(enemy.Hero.Health == 21, $"the Wrath dealt exactly 6 to the lone enemy hero: {enemy.Hero.Health}");
    }

    private static void NoShadowSpellKeepsTheBattlecryShut()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var enemy = game.Player2;
        MechanicProof.SetHand(player, Id);
        MechanicProof.Mana(player, 10);

        MechanicProof.Play(player, MechanicProof.InHand(player, Id));
        var pending = game.GetPendingDecisions().SingleOrDefault(d => d.Kind != DecisionKind.Options);
        Check(pending == null, "without a shadow spell while in hand no ability choice is open");
        Check(enemy.Hero.Health == 30, $"the battlecry did nothing: {enemy.Hero.Health}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("card-BE_012: " + message);
    }
}
