using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 始祖龟旅行者（VAC_518）：嘲讽。「亡语：抽一张其他嘲讽随从牌，其法力值消耗减少（2）点。」
    /// 从牌库里随机抽一张嘲讽随从牌（不是这张卡自己，重印也不算），抽到手（手牌没满）就给它挂衍生附魔
    /// VAC_518e（费用减 2）。抽牌走 EffectContext.DrawWhere（同 BE 的 Efflorescence），牌库里没有就不抽。
    /// </summary>
    internal static partial class TortollanTraveler
    {
        internal const int DbfId = 105892;
    }
}
