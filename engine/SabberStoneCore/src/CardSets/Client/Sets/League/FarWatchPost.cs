using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 前沿哨所（BAR_074）：「无法攻击。在你的对手抽一张牌后，使其法力值消耗增加（1）点（最高不超过 10 点）。」
    /// 「无法攻击」来自定义里的 CANT_ATTACK 标签（facts）。抽牌的税照窥密者阿拉巴斯特的写法
    /// （TriggerType.DRAW + ENEMY，事件目标是抽到的那张牌）：抽到且进了手牌、费用不到 10 的，挂一张
    /// +1 费用的附魔（BAR_074e「被发现了！」）。上限在触发时按当前费用判；每张抽到的牌每多一次触发
    /// （多张哨所）各挂各的附魔。抽到却没进手（手牌满烧掉）的不动。
    /// </summary>
    internal static partial class FarWatchPost
    {
        internal const int DbfId = 62583;
    }
}
