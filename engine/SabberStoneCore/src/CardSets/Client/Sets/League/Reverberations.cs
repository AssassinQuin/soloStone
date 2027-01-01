using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 回荡混响（JAM_031，dbf 98417）：「召唤一个随从的复制。复制和本体都会在受到伤害后死亡。」
    /// 目标可以是任一方场上的随从；复制的召唤走引擎现成的 SummonCopyTask（召到施法者这一边），
    /// 回声附魔（JAM_031e「受到伤害后死亡」）挂到复制和本体两张身上：附魔上的触发收全场伤害事件，
    /// 由触发源的 ENCHANTMENT_TARGET 过滤只认自己附着的随从，被打了（伤害结算完）就销毁。
    /// </summary>
    internal static partial class Reverberations
    {
        internal const int DbfId = 98417;
    }

    /// <summary> 回荡混响的附魔（JAM_031e）：「受到伤害后死亡。」附着随从每次伤害结算后立刻销毁。</summary>
    internal static partial class ReverbEcho
    {
        internal const int DbfId = 98418;
    }
}
