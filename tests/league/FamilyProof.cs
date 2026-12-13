using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// 牌族（E21，Actions/FamilyRules.cs）：卡表的行里没有标签的几组牌，由卡在自己的文件里申报，引擎别处只问 FamilyRules。
// 造光环和撤销触发器的两个辅助（CostLess、RemovedWhenPlayed）由用它们的卡各自证明：BT_020、GDB_726、SC_753、SC_755、SC_759。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class FamilyProof
{
    [GroupProof("family")]
    internal static void Run()
    {
        Declared();
        NothingElse();
        Console.WriteLine("PASS family: the Librams, the Zerg and the Protoss cards are found by their declaration");
    }

    private static void Declared()
    {
        foreach (string id in new[] { "BT_025", "GDB_137", "GDB_138" })
            Check(FamilyRules.Of(Cards.FromId(id)) == CardFamily.Libram, id + " is a Libram");
        foreach (string id in new[] { "SC_000", "SC_010", "SC_015" })
            Check(FamilyRules.Of(Cards.FromId(id)) == CardFamily.Zerg, id + " is Zerg");
        foreach (string id in new[] { "SC_753", "SC_755", "SC_759" })
            Check(FamilyRules.Of(Cards.FromId(id)) == CardFamily.Protoss, id + " is Protoss");
    }

    // 没有申报的卡、不是这一族的卡、空的参数，都答「不是」。
    private static void NothingElse()
    {
        Check(FamilyRules.Of(Cards.FromId("GAME_005")) == CardFamily.None, "the Coin belongs to no family");
        Check(FamilyRules.Of(Cards.FromId("CS2_172")) == CardFamily.None, "a Beast minion belongs to no family");
        Check(FamilyRules.Of(Cards.FromId("BT_020")) == CardFamily.None, "Aldor Attendant looks for Librams but is not one");
        Check(FamilyRules.Of(null) == CardFamily.None && !FamilyRules.Is((IPlayable)null, CardFamily.Zerg), "nothing is of no family");
        Check(!FamilyRules.Is(Cards.FromId("SC_010"), CardFamily.Protoss), "a Zerg card is not Protoss");
        Check(!FamilyRules.Is(Cards.FromId("SC_755"), CardFamily.Zerg), "a Protoss card is not Zerg");
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
