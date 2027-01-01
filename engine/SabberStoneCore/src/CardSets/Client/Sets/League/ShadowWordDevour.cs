using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 暗言术：噬（AV_324）：「选择一个随从。它从所有其他随从处各偷 1 点生命值。」
    /// 「其他随从」是两边的场上随从（引擎的 Interactable）；每个其他随从挂一张劣化（AV_324e3，减 1 生命的附魔），
    /// 选中的那张挂一张加生命附魔（AV_324e2，脚本数值是偷到的总数，一个附魔一次加完）。
    /// 生命被偷到 0 的随从当场死掉（照引擎的生命结算，走完整的死亡处理，亡语照发）。
    /// </summary>
    internal static partial class ShadowWordDevour
    {
        internal const int DbfId = 70020;
    }
}
