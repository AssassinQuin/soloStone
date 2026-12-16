using System;
using System.Linq;
using LeagueSim;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

// Zone 数组压实：每一条移除路径走完之后，区域数组在活区（0..Count）之外不留任何引用（幻影条目）。
// 2026-12-15 seed 103 的诊断：召唤链里有随从离开后区域数组没压实，读原数组的路径（重演器的 CaptureState 走
// BoardZone.Slots、UnlimitedZone.ChangeEntity 的 Array.FindIndex 扫全数组）能看见第 4 个幻影——还是刚移走
// 的那张；随机流从此对不上记录，3 局真实记录抛 "Can't add an opponent's entity to own Zones"，
// league-replay 常红，都是这一族。修法：四条 Remove（UnlimitedZone 一条、LimitedZone 两条、PositioningZone
// 一条）左移或缩位之后把空出来的尾槽清掉。这里按每一种移除形状直接钉住不变量。
// 检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class ZoneCompactionProof
{
    [GroupProof("zone-compaction")]
    internal static void Run()
    {
        EveryBoardRemovalShapeClearsTheVacatedSlot();
        UnlimitedZoneRemovalClearsTheVacatedSlot();
        SummonChainKeepsSlotsAndEnumerationAgreeing();
        Console.WriteLine("PASS zone compaction: every removal shape clears the vacated slot;"
            + " a summon chain that loses a member leaves Slots and the enumeration agreeing");
    }

    // 战场（PositioningZone，随实体删、按位置删两种形状）：移除以后数组活区之外是空的，再来的随从落在空槽上。
    private static void EveryBoardRemovalShapeClearsTheVacatedSlot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var a = LeagueCardsProof.Summon(player, "CS2_120");
        var b = LeagueCardsProof.Summon(player, "CS2_120");
        var c = LeagueCardsProof.Summon(player, "CS2_120");
        var board = player.BoardZone;
        Check(board.Count == 3 && board.Slots.Count == 3, $"three minions summoned: count {board.Count}, slots {board.Slots.Count}");
        Check(TailIsClear(board), "a full live range has nothing beyond it to begin with");

        board.Remove(b);                                                        // 中间一张，按实体删
        Check(board.Count == 2, $"the middle removal leaves two minions, not {board.Count}");
        Check(TailIsClear(board), "no reference beyond Count after a middle removal by entity: " + Describe(board));
        Check(board.Slots.Select(m => m.Id).SequenceEqual(new[] { a.Id, c.Id }),
            "the living members are the two that stayed, in order: " + Describe(board));

        board.Remove(1);                                                        // 最后一张，按位置删
        Check(board.Count == 1 && TailIsClear(board), "no reference beyond Count after removing the last by index: " + Describe(board));

        var d = LeagueCardsProof.Summon(player, "CS2_120");                     // 再来的落在空槽上
        Check(board.Count == 2 && board.Slots.Select(m => m.Id).SequenceEqual(new[] { a.Id, d.Id }),
            "a summon after the removals lands on the freed slot, no duplicate: " + Describe(board));
    }

    // 非限长区域（UnlimitedZone，置一旁/墓地这一类）：中间移除以后尾槽同样清空——ChangeEntity 的
    // Array.FindIndex 扫的是整个数组，尾槽里的幻影会被它当成还在这张区域里。
    private static void UnlimitedZoneRemovalClearsTheVacatedSlot()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var zone = (UnlimitedZone)player.SetasideZone;
        var x = Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp));
        var y = Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp));
        var z = Entity.FromCard(player, Cards.FromId(MechanicProof.Wisp));
        zone.Add(x);
        zone.Add(y);
        zone.Add(z);
        Check(zone.Count == 3 && TailIsClear(zone), "a fresh setaside zone holds exactly its three members");

        zone.Remove(y);
        Check(zone.Count == 2 && TailIsClear(zone),
            "no reference beyond Count after a middle removal from an unlimited zone: " + Describe(zone));
        Check(zone.SequenceEqual(new[] { x, z }), "the setaside zone lists the two that stayed, in order");
    }

    // 重演里翻车的形状：召唤链、链中有随从离场，之后读 Slots 的和按 Count 枚举的必须看到同一副场面。
    private static void SummonChainKeepsSlotsAndEnumerationAgreeing()
    {
        var game = MechanicProof.NewGame();
        var player = game.Player1;
        var m1 = LeagueCardsProof.Summon(player, "CS2_120");
        var m2 = LeagueCardsProof.Summon(player, "CS2_120");
        var m3 = LeagueCardsProof.Summon(player, "CS2_120");
        player.BoardZone.Remove(m2);                                            // 召唤链里有一张离开
        var m4 = LeagueCardsProof.Summon(player, "CS2_120");
        var board = player.BoardZone;
        Check(board.Slots.Count == board.Count && board.Count == 3,
            $"Slots and the enumeration agree after the chain: slots {board.Slots.Count}, count {board.Count}");
        Check(board.Slots.Select(m => m.Id).SequenceEqual(new[] { m1.Id, m3.Id, m4.Id }),
            "Slots read exactly the three living members in order, no phantom fourth: " + Describe(board));
        Check(board.GetAll().Select(m => m.Id).SequenceEqual(new[] { m1.Id, m3.Id, m4.Id }),
            "the enumeration reads the same three, no phantom fourth");
    }

    // 活区之外有没有引用：数组从 Count 起必须全是空槽。Backing 是 internal，proof 程序集看得见。
    private static bool TailIsClear<T>(Zone<T> zone) where T : class, IPlayable
    {
        T[] backing = zone.Backing;
        for (int i = zone.Count; i < backing.Length; i++)
            if (backing[i] != null)
                return false;
        return true;
    }

    private static string Describe<T>(Zone<T> zone) where T : class, IPlayable
    {
        T[] backing = zone.Backing;
        var ids = new System.Text.StringBuilder();
        for (int i = 0; i < backing.Length; i++)
            ids.Append(' ').Append(i < zone.Count ? "*" : "-").Append(backing[i] == null ? "_" : backing[i].Id);
        return $"count {zone.Count}, slots {(zone is BoardZone b ? b.Slots.Count : zone.Count)}, array [{ids}]";
    }

    private static void Check(bool condition, string message) => MechanicProof.Check(condition, message);
}
