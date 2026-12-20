using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using LeagueSim;

// 不变值 ②（设计 docs/superpowers/specs/2026-12-19-optimization-slimming-invariants-design.md 第 3.2 节）：同一个种子跨进程可复现。
// 模拟器起两个进程打同样三局（mcts、tiny-evaluator.onnx、16 模拟、波 8、全日志），第二个进程换成服务器 GC 并压内存档位；
// 两个进程是两个哈希种子（.NET 每个进程随机化字符串的哈希），引用序或哈希序要是渗进了结果，日志就会不一样。
// 每一局的日志逐行相同才算过（「# rerun:」那一行带着这次运行自己的日志目录，不比）。检查信息用英文。
internal static class DeterminismProof
{
    private const string MetaFile = "data/league/wild-meta-2026-12.json";

    private static void Check(bool value, string message) => Proof.Check(value, message);

    private static string Root() => Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(DeckList.FindFile(MetaFile))));

    private static void Run(string root, string logDir, (string Key, string Value)[] environment)
    {
        Directory.CreateDirectory(logDir);
        string model = Path.Combine(root, "tests", "league-tools", "data", "tiny-evaluator.onnx");
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach ((string key, string value) in environment) start.Environment[key] = value;
        start.ArgumentList.Add("run");
        start.ArgumentList.Add("-c");
        start.ArgumentList.Add("Release");
        start.ArgumentList.Add("--no-build");
        start.ArgumentList.Add("--project");
        start.ArgumentList.Add(Path.Combine(root, "sim", "league", "LeagueSim.csproj"));
        start.ArgumentList.Add("--");
        foreach (string argument in new[]
                 {
                     "--deck", "953d43b55ac7", "--opponent", "067cbecd0b99", "--games", "3", "--seed", "70001",
                     "--policy", "mcts", "--opponent-policy", "mcts", "--model", model, "--model2", model,
                     "--mcts-simulations", "16", "--mcts-wave", "8", "--log-dir", logDir,
                 })
            start.ArgumentList.Add(argument);
        using Process process = Process.Start(start);
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        Check(process.ExitCode == 0, "the simulator run finished its games (exit " + process.ExitCode + ")\n" + output);
    }

    // 日志的行，去掉「# rerun:」那一行（它带着这次运行自己的日志目录）。
    private static string[] Lines(string scratch, string run, string name) =>
        File.ReadAllLines(Path.Combine(scratch, run, name))
            .Where(line => !line.StartsWith("# rerun:", StringComparison.Ordinal)).ToArray();

    [GroupProof("league-determinism")]
    internal static void Run()
    {
        string root = Root();
        string scratch = Path.Combine(Path.GetTempPath(), "solostone-determinism-" + Guid.NewGuid().ToString("N"));
        Run(root, Path.Combine(scratch, "a"), Array.Empty<(string Key, string Value)>());
        Run(root, Path.Combine(scratch, "b"), new[]
        {
            ("DOTNET_gcServer", "1"), ("DOTNET_GCConserveMemory", "9"), ("DOTNET_TieredPGO", "0"),
        });
        string[] files = Directory.GetFiles(Path.Combine(scratch, "a")).Select(Path.GetFileName).OrderBy(name => name, StringComparer.Ordinal).ToArray();
        Check(files.Length == 3, "three game logs were written (" + files.Length + ")");
        foreach (string name in files)
            Check(Lines(scratch, "a", name).SequenceEqual(Lines(scratch, "b", name)), "the game log " + name + " differs across two processes");
        Directory.Delete(scratch, true);
        Console.WriteLine("PASS league determinism: the same three games played in two processes (the second on server GC) write identical game logs");
    }
}
