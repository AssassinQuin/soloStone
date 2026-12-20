using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// 引擎代码里点名的卡牌 ID。规则：卡牌定义（CardSets/）之外，引擎代码不认卡牌 ID——一张卡是通过自己文件里的声明
// （card.<属性>、一个标签、Rules.Declare(card, …)）告诉引擎它是什么的，ID 只出现在这张卡自己的文件里。
// 今天还没有做到：2026-12-13 量的是 1456 处。这是一把闸：只能少，不能多。
internal static class EngineIdsProof
{
    // 2026-12-13 的基线：1456 次（1181 行）。按目录：Actions 630、Loader 482、Model 148、Presentation 72、Tasks 60、
    // Kettle 34、Config 22、Conditions 3、Effects 5。同一天少了一处：Model 里的 Card.GetTigerCard（它改的是共享的定义）删掉了，
    // 猛虎之灵的虎在自己的卡牌定义里带着数值，所以是 1455，Model 147。
    // 同一夜（类 D、E、C 那一批）又少了三处，都在 Actions（630 → 627），所以是 1452（1177 行）：伤害上限改成了卡侧的声明
    // （Actions/DamageCapRules.cs），CombatRules 里写死的活化铠甲和博尔夫·碎盾两处删掉；宝库闯入者「发现之后」的触发改由
    // 卡自己的文件声明，DiscoverRealRules 里扫全场找它的那一处删掉。
    // 2026-12-20 的清理又少了 50 处（Actions 9、Loader 40、Model 1；627→618、482→442、147→146），
    // 总数 1402（1152 行）：按实测把基线降到这里。
    private const int Baseline = 1402;

    // 双引号里的卡牌 ID：SW_075、LOOT_017、CORE_LOE_011、GAME_005，带衍生牌和附魔的后缀（SW_075t、WW_0700p4e1、FP1_030e）。
    private static readonly Regex IdLiteral = new Regex(
        "\"[A-Z0-9]{1,8}(?:_[A-Z0-9]{1,8})*_[0-9]{1,5}[a-z]{0,3}[0-9]?[a-z]?[0-9]?\"", RegexOptions.Compiled);

    private static readonly Regex LineComment = new Regex("//.*$", RegexOptions.Compiled);

    [GroupProof("engine-ids")]
    internal static void Run()
    {
        string root = Repo();
        var byDirectory = new SortedDictionary<string, int>();
        var lines = new List<string>();
        int total = 0;
        foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "engine", "SabberStoneCore", "src"), "*.cs", SearchOption.AllDirectories))
        {
            string relative = file.Substring(root.Length + 1).Replace('\\', '/');
            // 卡牌定义是卡自己的文件：它点名自己和自己的衍生牌、附魔。
            if (relative.Contains("/bin/") || relative.Contains("/obj/") || relative.Contains("SabberStoneCore/src/CardSets/")) continue;
            string directory = relative.Substring("engine/SabberStoneCore/src/".Length).Split('/')[0];
            int number = 0;
            foreach (string text in File.ReadLines(file))
            {
                number++;
                int count = IdLiteral.Matches(LineComment.Replace(text, "")).Count;
                if (count == 0) continue;
                total += count;
                byDirectory[directory] = byDirectory.GetValueOrDefault(directory) + count;
                lines.Add($"{relative.Substring("engine/SabberStoneCore/src/".Length)}:{number} x{count}");
            }
        }
        Console.WriteLine($"engine code names a card id {total} times on {lines.Count} lines outside the card definitions; the baseline of 2026-12-20 is {Baseline}"
            + (byDirectory.Count == 0 ? "" : ": " + string.Join(", ", byDirectory.Select(pair => pair.Key + " " + pair.Value))));
        Proof.Check(lines.Count > 0, "the engine's sources were found under " + root);
        Proof.Check(total <= Baseline, total - Baseline + " more card ids are named in engine code than the baseline. A card tells the engine what it is " +
            "through a declaration in its own file; the engine does not learn its id. The directories above show where to look; " +
            "a count that went down is good news: lower the baseline here and say so in the commit.");
    }

    private static string Repo()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")) && Directory.Exists(Path.Combine(dir.FullName, "engine", "SabberStoneCore", "src")))
                return dir.FullName;
        throw new InvalidOperationException("the repository root was not found above " + AppContext.BaseDirectory);
    }
}
