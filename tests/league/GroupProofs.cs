using System;
using System.Linq;
using System.Reflection;

public enum ProofKind { Facility }

// 一个 proof 是一个不带参数的静态方法，挂上这个特性。Program 按反射找出全部 proof，所以加 proof 只是加方法，不用改调用清单。
[AttributeUsage(AttributeTargets.Method)]
public sealed class GroupProofAttribute : Attribute
{
    internal string Name { get; }
    internal ProofKind Kind { get; }
    public GroupProofAttribute(string name, ProofKind kind = ProofKind.Facility) { Name = name; Kind = kind; }
}

internal static class GroupProofs
{
    // 不带 --<name>-only 跑全部；带了只跑点名的。返回进程退出码：全部通过 0，有一个失败 1，名字不存在 2。
    internal static int Run(string[] args)
    {
        // proof 恒 CPU（进程自保）：OnnxEvaluator.Session 按模型路径做进程级缓存、提供者在会话构造时读一次
        // SOLOSTONE_ORT_DEVICE——容器常驻注入的 cuda 会让字母序靠前的 proof（league-advise）先建出 CUDA 会话，
        // 后面 proof 的进程内钉 CPU 就晚了，批/单归约序差把 route 顶过 1e-5（league-neural-policy 批跑红，
        // 2026-12-26 定案：会话级泄漏，非词表非负载）。在任何 proof、任何会话创建之前钉死。
        Environment.SetEnvironmentVariable("SOLOSTONE_ORT_DEVICE", "cpu");
        // 每次运行先报构建身份：引擎 dll 的构建时刻和大小。源文件改了、dll 还是旧的时刻，第一行就看得见
        // （--fast 同步把 obj/ 戳成和源同一秒、MSBuild 跳过编译的坑踩过多次，2026-12-15 加）。
        var engine = System.IO.Path.Combine(AppContext.BaseDirectory, "SabberStoneCore.dll");
        if (System.IO.File.Exists(engine))
            Console.WriteLine($"build: SabberStoneCore.dll {System.IO.File.GetLastWriteTimeUtc(engine):yyyy-MM-dd HH:mm:ss} UTC, "
                + new System.IO.FileInfo(engine).Length + " bytes");
        var entries = typeof(GroupProofs).Assembly.GetTypes()
            .SelectMany(type => type.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Select(method => (Method: method, Spec: method.GetCustomAttribute<GroupProofAttribute>()))
            .Where(entry => entry.Spec != null)
            .OrderBy(entry => entry.Spec.Name, StringComparer.Ordinal)
            .Select(entry => (entry.Spec, Run: (Action)entry.Method.CreateDelegate(typeof(Action))))
            .ToArray();
        // "--<name>-only": 去掉开头的 "--" 和结尾的 "-only"。
        var names = args.Where(arg => arg.StartsWith("--", StringComparison.Ordinal) && arg.EndsWith("-only", StringComparison.Ordinal))
            .Select(arg => arg.Substring(2, arg.Length - 7)).ToArray();
        foreach (string name in names)
        {
            if (entries.All(entry => entry.Item1.Name != name))
            {
                Console.WriteLine("FAIL no league proof is named " + name);
                return 2;
            }
        }
        var selected = names.Length == 0 ? entries : entries.Where(entry => names.Contains(entry.Item1.Name)).ToArray();
        // 一个失败不停：全部跑完，一次报全（2026-12-12 改；以前停在第一个失败上，改一次要跑很多遍）。
        var failed = new List<string>();
        foreach (var (spec, run) in selected)
        {
            try
            {
                run();
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                Console.WriteLine($"FAIL {spec.Name}: {error.Message}");
                // 断言不成立只有说明；别的异常是 proof 自己跑飞了，把出错的那几行调用栈打出来。
                if (!(error is Proof.Failure))
                    Console.WriteLine(string.Join(Environment.NewLine, error.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.None).Take(14)));
                failed.Add(spec.Name);
            }
        }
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
