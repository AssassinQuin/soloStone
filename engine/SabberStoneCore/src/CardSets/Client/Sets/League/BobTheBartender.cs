using System.Linq;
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
    /// 调酒师鲍勃（BG31_BOB）：「战吼：选择一项酒馆战棋绝技！」四张绝技是固定的法术代币
    /// （BG31_BOBt 到 t4），战吼开出四选一（DiscoverThenContinueTask 的固定选项，写法照 CORE 的西
    /// 亚马特），回答后把选中的那张从搁置区拿起来当法术当场施放（Generic.CastSpell；四张都是 0 费法术）。
    /// 当场施放是假设：卡面只说「选择一项」，四张都是瞬发效果，当场施放和酒馆战棋里的鲍勃动作一致；
    /// 就算按「进手牌再打」来写，结果也一样，只是晚一拍。
    /// 绝技里再开的选择（酒馆刷新的发现）是普通的选择，照样留给玩家答。
    /// </summary>
    internal static partial class BobTheBartender
    {
        internal const int DbfId = 117723;

        // 选中的绝技当场施放（它自己的费用没人付，代币是 0 费）。
        private static void Act(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (stack.Playables.SingleOrDefault() is Spell spell)
                Generic.CastSpell.Invoke(controller, game, spell, null, 0);
        }

        private static void Token(Card card)
        {
            card.Implemented = true;
        }
    }
}
