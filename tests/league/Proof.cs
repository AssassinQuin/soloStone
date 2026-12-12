using System;

// proof 的断言：不成立就抛异常，带上说明。说明用英文：有些 Windows 终端会把中文输出显示成乱码。
internal static class Proof
{
    // 断言不成立抛的是这一种；别的异常是 proof 自己跑飞了，GroupProofs 会把调用栈打出来。
    internal sealed class Failure : Exception
    {
        internal Failure(string message) : base(message) { }
    }

    internal static void Check(bool condition, string message)
    {
        if (!condition) throw new Failure(message);
    }
}
