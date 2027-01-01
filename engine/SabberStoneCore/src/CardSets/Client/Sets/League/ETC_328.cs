// 领舞（ETC_328）：亡语从牌库拉出一个攻击力比它小的随从。
using SabberStoneCore.Enchants;
// 挂钩点：单卡 DeathrattleTask（CustomTask），招募口径与 WON_345 一致（DeckZone.Remove + SummonBlock）。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 领舞（ETC_328，dbf 90941）：6 费 4/2 的圣骑士稀有随从。
    /// 卡面文本「亡语：从你的牌库中召唤一个攻击力小于本随从攻击力的随从。」
    /// 页面机制口径（Hearthstone Wiki 对应卡页已读，无 Rulings 节，机制标签 Deathrattle/Put into battlefield/Random）：
    /// 候选是牌库里的随从牌且攻击力严格小于本随从（读结算时的实际攻击力，含当场光环改过的值），候选多于一个时
    /// 随机选一（OnRandomHappened 记一笔）；没有候选则亡语空过，牌库不动；场满不召唤。牌库移出与上场的
    /// 招募口径与 WON_345 一致：DeckZone.Remove + Generic.SummonBlock，位置取亡语惯例位
    /// （EffectContext.DeathrattlePosition）。卡面文本以卡表行（enUS）为准。
    /// </summary>
    internal static class LeadDancer
    {
        [LeagueCard("ETC_328", 90941, Version = "ac29722a599c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask(SummonSmaller) };
        }

        private static void SummonSmaller(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var pool = controller.DeckZone.GetAll().OfType<Minion>()
                .Where(m => m.AttackDamage < ((Minion)source).AttackDamage).ToArray();
            if (pool.Length == 0) return;
            var recruited = pool[pool.Length == 1 ? 0 : game.Random.Next(pool.Length)];
            if (pool.Length > 1) game.OnRandomHappened(true);
            int position = EffectContext.DeathrattlePosition(controller, source);
            controller.DeckZone.Remove(recruited);
            Generic.SummonBlock(game, recruited, position, source);
        }
    }
}
