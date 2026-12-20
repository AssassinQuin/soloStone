using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 标准轮换（facts/league/sets.json，负责人 2026-12-20：「对卡使用卡牌池，根据版本来区分标准狂野；
// 通过配置加载当前版本自动维护狂野、标准卡池」）。一组断言：配置加载出的编号就是当前两年标准窗口
// +Core 的那七个、每个编号都有卡真的带着、标准窗口有一份真实的卡表、七个标准版本各抽一张归标准、
// 已退环境版本抽卡归狂野。检查信息用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class LeagueSetsProof
{
    private static readonly int[] Standard = { 1980, 1988, 1994, 1946, 1952, 1957, 1637 };

    [GroupProof("league-sets")]
    internal static void Run()
    {
        var config = StandardSets.StandardSetIds;
        Proof.Check(config.Count == Standard.Length && Standard.All(config.Contains),
            $"the rotation config loads exactly the 6 standard sets + core, got {config.Count}: {string.Join(",", config.OrderBy(i => i))}");

        var seen = new bool[Standard.Length];
        var standardCards = 0;
        foreach (var card in Cards.All)
        {
            var index = Array.IndexOf(Standard, card[GameTag.CARD_SET]);
            if (index >= 0)
            {
                seen[index] = true;
                standardCards++;
                Proof.Check(StandardSets.PoolMode(card) == CardPoolMode.Standard,
                    "a card in a standard set is Standard: " + card.Id);
            }
            else
                Proof.Check(StandardSets.PoolMode(card) == CardPoolMode.Wild,
                    "a card outside the standard sets is Wild: " + card.Id);
        }
        Proof.Check(seen.All(b => b),
            "every configured set id is carried by at least one card, missing: " +
            string.Join(",", Standard.Where((_, i) => !seen[i])));
        Proof.Check(standardCards > 1500, $"the standard window carries a real roster: {standardCards} cards");

        foreach (var id in new[] { "BE_004", "CATA_111", "CAP_003", "CORE_EX1_011", "EDR_469", "TLC_101", "TIME_045" })
            Proof.Check(StandardSets.PoolMode(Cards.FromId(id)) == CardPoolMode.Standard,
                "a 2025/2026 set card is Standard: " + id);
        foreach (var id in new[] { "REV_238", "AT_001", "ULD_003" })
            Proof.Check(StandardSets.PoolMode(Cards.FromId(id)) == CardPoolMode.Wild,
                "a rotated set card is Wild: " + id);

        Console.WriteLine($"  league-sets: {standardCards} cards in the standard window, {Standard.Length} sets configured");
    }
}
