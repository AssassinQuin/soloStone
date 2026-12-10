using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 殒命暗影（RLK_567）：「每当你施放一个法术，变形成为该法术的复制。」
    /// 照引擎里这张卡的核心系列重印（CORE_RLK_567，Sets/CORE/ShadowOfDemise.cs）的写法：进手时给自己挂上
    /// 引擎已经登记的复现附魔 RLK_567e2（离手即失效）。它在手里时，本家每施放完一个法术，就把它变形成为那个法术
    /// （HandProgressRules.TransformHeld）；附魔跟着保留下来，所以下一次施放照样再变。
    /// </summary>
    internal static class ShadowOfDemise
    {
        internal const int DbfId = 86092;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { HandEntryTask = new CustomTask((g, c, s, t, stack) =>
                HandProgressRules.EnrollHeldForm((IPlayable)s, "RLK_567e2")) };
        }
    }
}
