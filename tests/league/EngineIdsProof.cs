using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// 引擎代码里点名的卡牌 ID。规则：卡牌定义（CardSets/）之外，引擎代码不认卡牌 ID——一张卡是通过自己文件里的声明
// （card.<属性>、一个标签、Rules.Declare(card, …)）告诉引擎它是什么的，ID 只出现在这张卡自己的文件里。
// 这是一把闸：只能少，不能多。基线每次下调都在提交说明里写一笔，逐批的来龙去脉在 git 历史里。
// 基线按 SOLOSTONE_DUMP_ENGINE_IDS 落的 TSV 台账实测（private/audit/）；量具 regex 放宽到多 id 空格串。
// Classic 赛制退役删掉三个点名 VAN_ 卡的 Loader 文件（ClassicCardRules 39、ClassicMatchCatalog 11、
// PinnedClassicCatalog 4），489 → 435。
internal static class EngineIdsProof
{
    private const int Baseline = 435;

    // 双引号字符串里的卡牌 ID token：SW_075、LOOT_017、CORE_LOE_011、GAME_005，带衍生牌和附魔的后缀（SW_075t、WW_0700p4e1、FP1_030e）。
    // 逐 token 匹配：前后不得再接标识符字符（不吃更长串的碎片），末尾的变长 lookbehind 断言「本行此位置之前有奇数个引号」＝在串内，
    // 所以普通代码里的标识符（TAG_SCRIPT_DATA_NUM_1 一类）和块注释里的裸 id 都不计；"A_1 B_2" 这种空格多 id 串逐个计。
    private static readonly Regex IdLiteral = new Regex(
        "(?<![A-Za-z0-9_])[A-Z0-9]{1,8}(?:_[A-Z0-9]{1,8})*_[0-9]{1,5}[a-z]{0,3}[0-9]?[a-z]?[0-9]?(?![A-Za-z0-9_])"
        + "(?<=(?:[^\"]*\"[^\"]*\")*[^\"]*\"[^\"]*)", RegexOptions.Compiled);

    private static readonly Regex LineComment = new Regex("//.*$", RegexOptions.Compiled);

    [GroupProof("engine-ids")]
    internal static void Run()
    {
        string root = Repo();
        var byDirectory = new SortedDictionary<string, int>();
        var lines = new List<string>();
        // 台账：SOLOSTONE_DUMP_ENGINE_IDS 给了路径就落一份 TSV（file/line/count/literals），
        // 给批次清理当输入；不给就什么都不写，proof 行为不变。
        var ledger = new List<string>();
        int total = 0;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "engine", "SabberStoneCore", "src"), "*.cs", SearchOption.AllDirectories))
        {
            string relative = file.Substring(root.Length + 1).Replace('\\', '/');
            // 卡牌定义是卡自己的文件：它点名自己和自己的衍生牌、附魔。
            if (relative.Contains("/bin/") || relative.Contains("/obj/") || relative.Contains("SabberStoneCore/src/CardSets/")) continue;
            string directory = relative.Substring("engine/SabberStoneCore/src/".Length).Split('/')[0];
            string path = relative.Substring("engine/SabberStoneCore/src/".Length);
            int number = 0;
            foreach (string text in File.ReadLines(file))
            {
                number++;
                MatchCollection matches = IdLiteral.Matches(LineComment.Replace(text, ""));
                if (matches.Count == 0) continue;
                total += matches.Count;
                byDirectory[directory] = byDirectory.GetValueOrDefault(directory) + matches.Count;
                lines.Add($"{path}:{number} x{matches.Count}");
                ledger.Add($"{path}\t{number}\t{matches.Count}\t{string.Join(",", matches.Select(m => m.Value))}");
            }
        }
        string ledgerPath = Environment.GetEnvironmentVariable("SOLOSTONE_DUMP_ENGINE_IDS");
        if (!string.IsNullOrEmpty(ledgerPath))
        {
            string? ledgerDir = Path.GetDirectoryName(Path.GetFullPath(ledgerPath));
            if (!string.IsNullOrEmpty(ledgerDir)) Directory.CreateDirectory(ledgerDir);
            File.WriteAllLines(ledgerPath, ledger);
            Console.WriteLine($"engine-ids ledger written to {ledgerPath} ({ledger.Count} lines)");
        }
        Console.WriteLine($"engine code names a card id {total} times on {lines.Count} lines outside the card definitions; the baseline is {Baseline}"
            + (byDirectory.Count == 0 ? "" : ": " + string.Join(", ", byDirectory.Select(pair => pair.Key + " " + pair.Value))));
        Proof.Check(lines.Count > 0, "the engine's sources were found under " + root);
        Proof.Check(total <= Baseline, total - Baseline + " more card ids are named in engine code than the baseline. A card tells the engine what it is " +
            "through a declaration in its own file; the engine does not learn its id. The directories above show where to look; " +
            "a count that went down is good news: lower the baseline here and say so in the commit.");
    }

    private static string Repo()
    {
        // 归一的构建输出把产物挪到共享卷（Directory.Build.props）：程序集位置向上走不再经过仓库，容器把
        // SOLOSTONE_REPO（树模式/常驻/LSP）或 SOLOSTONE_DIR（fast 卷树）指到树根，优先用。
        var fromEnv = Environment.GetEnvironmentVariable("SOLOSTONE_REPO") ?? Environment.GetEnvironmentVariable("SOLOSTONE_DIR");
        if (fromEnv != null && File.Exists(Path.Combine(fromEnv, "AGENTS.md")) && Directory.Exists(Path.Combine(fromEnv, "engine", "SabberStoneCore", "src")))
            return fromEnv;
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "engine", "SabberStoneCore", "src")))
                return dir.FullName;
        throw new InvalidOperationException("the repository root was not found above " + AppContext.BaseDirectory);
    }
}
