namespace LeagueSim;

/// <summary>
/// 前推标签的读侧遗留：往后模拟以线策略当判官的标注器已随训练线退役（线策略只留作测试对手），本类只剩
/// 标签有效性这条规则——旧样本文件（格式 6 步起带的 rollouts 四格）读回来时，<see cref="SampleSet"/> 按它标
/// <see cref="SampleDecision.LabelValid"/>。新写的样本不再产生标签：决定头的 rollouts 字段恒 0，字段保留是为
/// 格式稳定（solostone-samples/5 不再升版，旧文件仍可读）。判定器缺位的替代（模型自推前推 or A3 质量字段）
/// 是训练线的待办，不在这里实现。
/// </summary>
public sealed class RolloutLabel
{
    /// <summary>崩了的和没打完的合起来没超过一半，标签可信；至少要打完一局。</summary>
    internal static bool IsValid(int attempted, int completed) => completed > 0 && completed >= attempted - completed;
}
