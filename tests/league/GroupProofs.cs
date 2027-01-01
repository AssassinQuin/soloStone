// 联赛测试入口。分片由同一份程序集枚举，每个子进程独立持有引擎静态状态。
using System;
using System.Diagnostics;
using System.Linq;
using System.Reflection;

/// <summary>为测试方法声明主名和可选的专项组名，同一方法命中多个名字也只执行一次。</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class GroupProofAttribute : Attribute
{
    internal string Name { get; }
    internal string[] Groups { get; }
    public GroupProofAttribute(string name, params string[] groups) { Name = name; Groups = groups; }
}

internal static class GroupProofs
{
    // 不带 --<name>-only 跑全部；带了只跑点名的。返回进程退出码：全部通过 0，有一个失败 1，名字不存在 2。
    internal static int Run(string[] args)
    {
        // 评估器按模型路径缓存会话，必须在首次加载前固定 CPU，避免 GPU 归约误差。
        Environment.SetEnvironmentVariable("SOLOSTONE_ORT_DEVICE", "cpu");
        var entries = typeof(GroupProofs).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Select(method => (Method: method, Spec: method.GetCustomAttribute<GroupProofAttribute>()))
            .Where(entry => entry.Spec != null)
            .OrderBy(entry => entry.Spec.Name, StringComparer.Ordinal)
            .Select(entry => (entry.Spec, Run: (Action)entry.Method.CreateDelegate(typeof(Action))))
            .ToArray();
        if (args.SequenceEqual(new[] { "--list-proofs" }))
        {
            // 预留 SDK 与编译服务的空间。内存限制未知时退回串行。
            long gib = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes >> 30;
            int workers = (int)Math.Clamp(Math.Min(Environment.ProcessorCount, gib - 1), 1, 4);
            Console.WriteLine($"workers {workers}");
            foreach (var entry in entries) Console.WriteLine(entry.Spec.Name);
            return 0;
        }
        var engine = Path.Combine(AppContext.BaseDirectory, "SabberStoneCore.dll");
        if (File.Exists(engine))
            Console.WriteLine($"build: SabberStoneCore.dll {File.GetLastWriteTimeUtc(engine):yyyy-MM-dd HH:mm:ss} UTC, "
                + new FileInfo(engine).Length + " bytes");
        var names = args.Where(arg => arg.StartsWith("--", StringComparison.Ordinal) && arg.EndsWith("-only", StringComparison.Ordinal))
            .Select(arg => arg.Substring(2, arg.Length - 7)).ToArray();
        // 分片按主名分配，展开组名会让跨分片的专项重复执行。
        bool shard = args.Contains("--shard");
        bool Matches(GroupProofAttribute spec, string name) =>
            spec.Name == name || (!shard && spec.Groups.Contains(name));
        foreach (string name in names)
        {
            if (entries.All(entry => !Matches(entry.Spec, name)))
            {
                Console.WriteLine("FAIL no league proof is named " + name);
                return 2;
            }
        }
        var selected = names.Length == 0 ? entries : entries.Where(entry => names.Any(name => Matches(entry.Spec, name))).ToArray();
        // 普通断言失败继续收集。同一进程无法安全中止卡死的引擎动作，超时让该分片失败。
        var failed = new List<string>();
        var total = Stopwatch.StartNew();
        foreach (var (spec, run) in selected)
        {
            Console.WriteLine($"proof START {spec.Name} pid={Environment.ProcessId} {run.Method.DeclaringType?.Name}.{run.Method.Name}");
            var timer = Stopwatch.StartNew();
            using var guard = new Timer(_ =>
            {
                Console.Error.WriteLine($"FAIL timeout {spec.Name} after 180s");
                Environment.Exit(124);
            }, null, TimeSpan.FromMinutes(3), Timeout.InfiniteTimeSpan);
            bool passed = false;
            try
            {
                run();
                passed = true;
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                Console.WriteLine($"FAIL {spec.Name}: {error.Message}");
                // 断言不成立只有说明；别的异常是 proof 自己跑飞了，把出错的那几行调用栈打出来。
                if (!(error is Proof.Failure))
                    Console.WriteLine(string.Join(Environment.NewLine, error.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.None).Take(14)));
                failed.Add(spec.Name);
            }
            finally
            {
                Console.WriteLine(FormattableString.Invariant($"proof {(passed ? "PASS" : "FAIL")} {spec.Name} {timer.Elapsed.TotalSeconds:F6}s"));
            }
        }
        Console.WriteLine(FormattableString.Invariant($"timing: pid={Environment.ProcessId} {selected.Length} proofs {total.Elapsed.TotalSeconds:F3}s"));
        if (failed.Count > 0)
        {
            Console.WriteLine($"FAIL {failed.Count} of {selected.Length} league proofs: {string.Join(", ", failed)}");
            return 1;
        }
        Console.WriteLine(names.Length == 0
            ? $"PASS {selected.Length} league proofs"
            : $"PASS {selected.Length} league proofs ({string.Join(", ", names)})");
        return 0;
    }
}
