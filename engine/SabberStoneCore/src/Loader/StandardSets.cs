using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>卡的卡池归属：标准（当前标准窗口的版本）或狂野（其余一切）。</summary>
    internal enum CardPoolMode
    {
        Standard,
        Wild
    }

    /// <summary>
    /// 标准轮换（facts/league/sets.json，负责人 2026-12-20：「对卡使用卡牌池，根据版本来区分标准狂野；
    /// 通过配置加载当前版本自动维护狂野、标准卡池」）。卡的归属由版本（tag 183 的 CardSet 编号）决定：
    /// 编号在配置列出的标准版本（含 Core）里就是标准，否则狂野。配置和 wild.json 一样作为嵌入资源随引擎走，
    /// 改了要重编——轮换一季度最多一次，可接受。维护：季度上新版本在当年里加一条，年度轮换移出最老一年
    /// （现行两年制：当前+上一年，2026-12-20 按 wiki 核对）。
    /// </summary>
    internal static class StandardSets
    {
        private const string Resource = "SabberStoneCore.Resources.Facts.League.sets.json";

        /// <summary>配置列出的全部标准版本编号（含 Core）。配置损坏在这里就炸：轮换改错立刻看得见。</summary>
        internal static readonly HashSet<int> StandardSetIds = ReadStandardSetIds();

        /// <summary>同一配置的版本代号（"CATACLYSM"…），给按代号问的池目录比对用（OfflinePoolPolicy 的单源，2026-12-21 P1）。</summary>
        internal static readonly HashSet<string> StandardSetCodes = ReadStandardSetCodes();

        private static HashSet<string> ReadStandardSetCodes()
        {
            using (var stream = typeof(StandardSets).Assembly.GetManifestResourceStream(Resource))
            {
                if (stream == null)
                    throw new InvalidDataException("Missing embedded resource: facts/league/sets.json");
                using (var reader = new StreamReader(stream))
                {
                    var codes = new HashSet<string>(StringComparer.Ordinal);
                    foreach (Match match in Regex.Matches(reader.ReadToEnd(), "\"code\"\\s*:\\s*\"([^\"]+)\""))
                        if (!codes.Add(match.Groups[1].Value))
                            throw new InvalidDataException("Duplicate set code in facts/league/sets.json: " + match.Value);
                    if (codes.Count < 4)
                        throw new InvalidDataException(
                            "facts/league/sets.json parsed to too few standard set codes (expected 6 sets + core): " + codes.Count);
                    return codes;
                }
            }
        }

        /// <summary>这张卡属于哪个卡池：版本编号在标准轮换配置里就是标准，否则狂野（卡不带 183 也归狂野）。</summary>
        internal static CardPoolMode PoolMode(Card card) =>
            StandardSetIds.Contains(card[GameTag.CARD_SET]) ? CardPoolMode.Standard : CardPoolMode.Wild;

        // 闭式读取（CardFacts 同一立场：引擎不背通用 JSON 解析器）：这张配置引擎只需要「"id": 数字」的清单，
        // code/name/years 结构是给人维护看的，正则把 id 提出来就够；配坏由条数下限和 league-sets proof 把关。
        private static HashSet<int> ReadStandardSetIds()
        {
            using (var stream = typeof(StandardSets).Assembly.GetManifestResourceStream(Resource))
            {
                if (stream == null)
                    throw new InvalidDataException("Missing embedded resource: facts/league/sets.json");
                using (var reader = new StreamReader(stream))
                {
                    var ids = new HashSet<int>();
                    foreach (Match match in Regex.Matches(reader.ReadToEnd(), "\"id\"\\s*:\\s*(\\d+)"))
                        if (!ids.Add(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture)))
                            throw new InvalidDataException("Duplicate set id in facts/league/sets.json: " + match.Value);
                    if (ids.Count < 4)
                        throw new InvalidDataException(
                            "facts/league/sets.json parsed to too few standard sets (expected 6 sets + core): " + ids.Count);
                    return ids;
                }
            }
        }
    }
}
