using System;

// proof 的断言：不成立就抛异常，带上说明。说明用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class Proof
{
    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
