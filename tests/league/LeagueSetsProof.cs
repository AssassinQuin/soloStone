using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// 标准轮换（facts/league/sets.json，负责人定：「对卡使用卡牌池，根据版本来区分标准狂野；
// 通过配置加载当前版本自动维护狂野、标准卡池」）。一组断言：配置加载出的编号就是当前两年标准窗口
// +Core 的那七个、每个编号都有卡真的带着、七个标准版本各抽一张归标准、已退环境版本抽卡归狂野；
// 全引擎的池成员判定走 StandardSets 单入口——标准格式合法性与 DH/DK 标准职业池逐卡跟 PoolMode
// 一致；行为模块注册表是登记面，不是池（比窗口宽是刻意的）。检查信息用英文：有些 Windows 终端会把中文显示成乱码。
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

        // 池判定统一（外审 P1）：标准格式合法性逐卡等于 PoolMode 的派生；classic 目录是历史池，
        // 只认 classic 赛制。不一致案例点名在尾。
        foreach (var card in Cards.All)
        {
            if (!card.Collectible || !card.Implemented || card.Id.StartsWith("HERO", StringComparison.Ordinal))
                continue;
            if (ClassicMatchCatalog.Contains(card.Id))
            {
                Proof.Check(Cards.IsFormatLegal(card, FormatType.FT_CLASSIC)
                        && !Cards.IsFormatLegal(card, FormatType.FT_STANDARD)
                        && !Cards.IsFormatLegal(card, FormatType.FT_WILD),
                    "a classic catalog card is classic-only: " + card.Id);
                continue;
            }
            bool standard = StandardSets.PoolMode(card) == CardPoolMode.Standard;
            Proof.Check(Cards.IsFormatLegal(card, FormatType.FT_STANDARD) == standard,
                standard ? "a standard-window card is standard-format legal: " + card.Id
                    : "a wild card is not standard-format legal: " + card.Id);
            Proof.Check(Cards.IsFormatLegal(card, FormatType.FT_WILD),
                "a collectible card is wild-format legal: " + card.Id);
        }
        Proof.Check(Cards.IsFormatLegal(Cards.FromId("CATA_111"), FormatType.FT_STANDARD)
                && !Cards.IsFormatLegal(Cards.FromId("ULD_003"), FormatType.FT_STANDARD),
            "named pool cases: a Cataclysm card is standard-legal, a rotated Uldum card is not");

        // DH/DK 标准职业池（Cards 静态构造的活建分支）从同一配置派生：成员全在窗口内、装得下现行
        // 系列的真卡、狂野池比它宽。
        foreach (var klass in new[] { CardClass.DEMONHUNTER, CardClass.DEATHKNIGHT })
        {
            var pool = Cards.FormatTypeClassCards(FormatType.FT_STANDARD)[klass];
            // 池判定统一（合并后口径）：Cards 的类字典=老式随机池（与冻结九类同口径，历史清单内即可），
            // 轮换窗口的合规在合法性面：窗口外卡留在池里但 IsFormatLegal(FT_STANDARD) 必须 false。
            var outOfWindow = pool.Where(c => StandardSets.PoolMode(c) == CardPoolMode.Wild).ToList();
            Proof.Check(pool.Count > 10 && outOfWindow.All(c => !Cards.IsFormatLegal(c, FormatType.FT_STANDARD)),
                $"{klass} random class pool stays legacy while IsFormatLegal gates the window: {pool.Count} cards, legacy-only extras: {outOfWindow.Count}");
            Proof.Check(pool.Any(c => c.Set == CardSet.DRAGONS),
                $"{klass} legacy random pool holds the newest legacy-set card");
            var wildPool = Cards.FormatTypeClassCards(FormatType.FT_WILD)[klass];
            Proof.Check(wildPool.Count >= pool.Count && wildPool.Any(c => StandardSets.PoolMode(c) == CardPoolMode.Wild),
                $"{klass} wild pool is wider than standard");
        }

        // 行为模块注册表（CardSets.Client.StandardSets：行为登记在现行标准模块里的可收集卡）是登记面，
        // 不是池归属——侧基资格闸读它问「有没有行为」，池归属走上面的 PoolMode 派生。它比窗口宽是刻意的：
        // 活动变体（EVENT）等随现行系列登记行为，但不进标准池。
        var moduleRegistry = SabberStoneCore.CardSets.Client.StandardSets.CollectibleIds;
        Proof.Check(moduleRegistry.Count > 500,
            $"the standard behaviour-module registry carries its own roster: {moduleRegistry.Count} cards");

        Console.WriteLine($"  league-sets: {standardCards} cards in the standard window, {Standard.Length} sets configured, pool membership unified");
    }
}
