using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// 临时法力的回合边界行为（引擎回合流程）：未花完的临时法力在回合边界滞留、己方下回合开局的资源阶段才清零
// （Game.MainRessources）——与真实客户端的 tag 流一致：记录 game-2026_12_30_18_59_51-03 步 27-29 里，
// 回合末未花的硬币法力（left 1）在对手整回合都在，己方下回合才归零；改成「回合结束清零」会让该记录
// 新增 diff（实测 mismatch +1 行、firstMismatchStep 99→29），本 proof 把现行行为钉成基线防止回潮。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class TempManaExpiryProof
{
    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);

    [GroupProof("temp-mana-expiry")]
    internal static void Run()
    {
        UnspentTemporaryManaSurvivesTheTurnBoundary();
        SpendingDuringTheTurnIsUnchanged();
        SpendingAllManaConsumesTheTemporaryCrystals();
        NextTurnGrantStillWorks();
    }

    // 本回合加的临时法力，不花：回合边界不清，对手回合里还是原值；己方下回合开局（MainRessources）才清零。
    // wiki Mana 页的「temporary Mana Crystals for that turn only」说的是可用窗口，不含 tag 的清理时机——
    // tag 级的清理点以重演记录为准（上文）。
    private static void UnspentTemporaryManaSurvivesTheTurnBoundary()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Mana(player, 10);
        Generic.AddTempMana(player, 2);
        Check(player.TemporaryMana == 2, $"set up: two temporary mana, {player.TemporaryMana}");
        Check(player.RemainingMana == 12, $"temporary mana goes above maximum (patch 29.0): {player.RemainingMana}");
        MechanicProof.EndTurn(player);
        Check(player.TemporaryMana == 2, $"unspent temporary mana survives the turn boundary: {player.TemporaryMana}");
        Check(game.CurrentPlayer == foe, "the turn passes to the opponent");
        Check(foe.TemporaryMana == 0, $"the opposing side holds no temporary mana: {foe.TemporaryMana}");
        MechanicProof.EndTurn(foe);
        Check(player.TemporaryMana == 0, $"the stale value clears at the player's own next turn start: {player.TemporaryMana}");
    }

    // 本回合授予、本回合花掉：临时法力先于永久水晶支付（SpendMana），花完归零，账目与对方互不干扰。
    private static void SpendingDuringTheTurnIsUnchanged()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        MechanicProof.Mana(player, 5, used: 5);
        Check(player.RemainingMana == 0, $"set up: five crystals all spent, {player.RemainingMana} mana left");
        MechanicProof.SetHand(player, MechanicProof.Coin, MechanicProof.Boar);
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Coin));
        Check(player.TemporaryMana == 1 && player.RemainingMana == 1,
            $"the coin grants one temporary mana: temp {player.TemporaryMana}, left {player.RemainingMana}");
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Boar));
        Check(player.TemporaryMana == 0, $"the temporary crystal pays for the boar and disappears: {player.TemporaryMana}");
        Check(player.UsedMana == 5, $"permanent crystals are untouched while temporary covers the cost: used {player.UsedMana}");
        Generic.AddTempMana(player, 3);
        Check(player.RemainingMana == 3, $"three temporary mana left unspent: {player.RemainingMana}");
        MechanicProof.EndTurn(player);
        Check(player.TemporaryMana == 3, $"the unspent temporary mana carries past the turn boundary: {player.TemporaryMana}");
    }

    // 「消耗你所有的法力值」的禁制法术（禁忌烈焰）把临时水晶一并花掉：字段当场清零，UsedMana 只记永久水晶
    // （Advanced rulebook 的 Spend mana 一条：TEMP_RESOURCES 置 0、RESOURCES_USED 置 RESOURCES）。
    private static void SpendingAllManaConsumesTheTemporaryCrystals()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        LeagueCardsProof.Summon(foe, MechanicProof.Boar);
        var boar = foe.BoardZone[0];
        MechanicProof.Mana(player, 3);
        MechanicProof.SetHand(player, MechanicProof.Coin, "OG_086");
        MechanicProof.Play(player, MechanicProof.InHand(player, MechanicProof.Coin));
        Check(player.TemporaryMana == 1 && player.RemainingMana == 4,
            $"set up: three crystals plus the coin: temp {player.TemporaryMana}, left {player.RemainingMana}");
        MechanicProof.Play(player, MechanicProof.InHand(player, "OG_086"), boar);
        Check(player.TemporaryMana == 0, $"the forbidden flame spends the temporary crystal with the rest: {player.TemporaryMana}");
        Check(player.RemainingMana == 0 && player.UsedMana == 3,
            $"all four mana went into the flame (used counts the permanent three): left {player.RemainingMana}, used {player.UsedMana}");
        Check(foe.BoardZone.Count == 0, "the flame's four damage killed the 1/1 boar");
        MechanicProof.EndTurn(player);
        Check(player.TemporaryMana == 0, $"nothing temporary is left to carry across the boundary: {player.TemporaryMana}");
    }

    // 下一回合型的临时法力（烧痕幼龙的 NextTurnMana 路径）不受波及：回合开局转成现值，当回合可用，下回合开局清掉。
    private static void NextTurnGrantStillWorks()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var foe = game.Player2;
        MechanicProof.Mana(player, 5);
        TemporaryRules.NextTurnMana(player);
        MechanicProof.EndTurn(player);
        Check(player.TemporaryMana == 0, $"nothing is granted in the granting turn itself: {player.TemporaryMana}");
        Check(game.CurrentPlayer == foe, "the turn passes to the opponent");
        MechanicProof.EndTurn(foe);
        Check(player.TemporaryMana == 1, $"the pending mana turns temporary at the turn start: {player.TemporaryMana}");
        Check(player.RemainingMana == 7, $"six crystals plus the granted one: {player.RemainingMana}");
        MechanicProof.EndTurn(player);
        Check(player.TemporaryMana == 0, $"the granted portion is taken back at the turn boundary (GrantedMana): {player.TemporaryMana}");
        MechanicProof.EndTurn(game.CurrentPlayer);
        Check(player.TemporaryMana == 0, $"nothing carries into the player's next turn: {player.TemporaryMana}");
        Check(foe.TemporaryMana == 0, $"the opponent never holds temporary mana: {foe.TemporaryMana}");
    }
}
