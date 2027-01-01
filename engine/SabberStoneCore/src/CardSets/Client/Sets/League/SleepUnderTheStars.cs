using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 星夜露宿（VAC_907）：「选择三次：抽两张牌；获得5点护甲值；或者复原三个法力水晶。」
    /// 三个选项是衍生法术 VAC_907t1（抽两张）、VAC_907t2（5 点护甲）、VAC_907t3（复原三个水晶），
    /// 每个的效果写在它自己身上。选择三次是连着三次选择，每次三个选项都在（可以重复选同一个），
    /// 每次选中就把选中的那张法术施放掉（Generic.CastSpell，和引擎里 CAST 类选择的做法一样）。
    /// 三次选择之间法术本体挂着等回答（引擎的待回答决定，DecisionSpellTask）；
    /// 被别的效果间接施放时由引擎自己随机选完。
    /// </summary>
    internal static partial class SleepUnderTheStars
    {
        internal const int DbfId = 105813;
        internal const int BearDbfId = 111997;

        // 一轮选择：固定的三个选项。每次新建一个，三次选择各有自己的选项实体。
        private static ISimpleTask Pick() => new DiscoverThenContinueTask("VAC_907t1", "VAC_907t2", "VAC_907t3");

        // 选中哪张就把哪张施放掉（它从搁置区进墓地，效果按它自己的文本结算）。
        private static readonly ISimpleTask Cast = new CustomTask((g, c, s, t, k) => {
            var chosen = k.Playables.LastOrDefault();
            if (chosen != null && chosen.Zone == c.SetasideZone) Generic.CastSpell(c, g, (Spell)chosen, null, 0);
        });
    }
}
