using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 音箱践踏者（JAM_034）：「可交易 战吼：下个回合敌方法术的法力值消耗增加（2）点。」
    /// 可交易来自定义里的 TRADEABLE 标签（交易是引擎自己的通道）。战吼和异教低阶牧师共用
    /// EnemySpellTax：税附魔是 JAM_034e「太吵了」（+2、只看法术、对手回合结束过期）。
    /// </summary>
    internal static class SpeakerStomper
    {
        internal const int DbfId = 95405;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                EnemySpellTax.Apply(g, c, (IPlayable)s, "JAM_034e")) };
        }
    }
}
