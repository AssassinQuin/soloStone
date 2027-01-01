using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 经理马林（VAC_702）：「战吼：选择一张神奇宝藏。将其余 3 张洗入你的牌库。」四张宝藏是固定的
    /// 代币（VAC_702t 到 t4），战吼开出四选一（DiscoverThenContinueTask 的固定选项，写法照 CORE 的
    /// 黑暗贩子 DarkPeddler）：选中的进手牌（原实体，_CREATOR 记的是马林），其余三张洗进自己的牌库。
    /// 选中的进手牌是假设：卡面只说「选择一张」，卡赞库斯药水、黑暗贩子都是这个走向，马林的实战录像
    /// 也是宝藏先进手牌。
    /// </summary>
    internal static partial class MarinTheManager
    {
        internal const int DbfId = 106682;
        private static readonly string[] Treasures = { "VAC_702t", "VAC_702t2", "VAC_702t3", "VAC_702t4" };

        // 其余三张洗入牌库（随机位置，Generic.ShuffleIntoDeck），选中的进手牌（手牌满就烧掉）。
        // 选中的先从旁区拿出来再进手牌：引擎的 AddHand 不会自己把它从原来的区域摘掉，别的卡也都先走 Generic.RemoveFromZone。
        // 2026-12-13 的冒烟局：战吼触发两次时，第一次选中的那张进了手牌却还留在旁区的列表里，第二次交付去拿「其余的」就撞上它。
        private static void Deliver(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var chosen = stack.Playables.SingleOrDefault();
            if (chosen == null) return;
            Generic.RemoveFromZone(controller, chosen);
            var others = controller.SetasideZone
                .Where(p => p[GameTag.CREATOR] == source.Id && Treasures.Contains(p.Card.Id) && p.Id != chosen.Id).ToArray();
            foreach (var treasure in others)
                Generic.ShuffleIntoDeck(controller, source, controller.SetasideZone.Remove(treasure));
            Generic.AddHandPhase(controller, chosen);
        }

        private static void Token(Card card)
        {
            card.Implemented = true;
        }
    }
}
