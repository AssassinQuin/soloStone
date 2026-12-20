using System;
using System.Diagnostics;

namespace LeagueSim;

/// <summary>
/// 进程内存的一行读数（基准量具，2026-12-19）：工作集、私有字节、托管堆，单位 MB（向下取整）。只读，不改任何状态。
/// <see cref="OnnxEvaluator.Session"/> 在建会话前后各打一行——两行的差就是这个模型的会话（CUDA 提供者连着 CUDA 上下文）
/// 占掉的内存；对局汇总的末尾再打一行。
/// </summary>
public static class MemoryReport
{
    public static string Read(string label)
    {
        using Process process = Process.GetCurrentProcess();
        long workingSet = process.WorkingSet64, privateBytes = process.PrivateMemorySize64, managed = GC.GetTotalMemory(false);
        return $"memory [{label}]: working set {workingSet >> 20} MB, private {privateBytes >> 20} MB, managed heap {managed >> 20} MB";
    }
}
