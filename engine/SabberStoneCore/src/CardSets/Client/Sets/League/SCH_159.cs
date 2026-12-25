using System.Linq;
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
    /// 裂心者伊露希亚（SCH_159，dbf 59643）：3 费 1/3 牧师传说随从。
    /// 卡面文本「战吼：直到回合结束，将你的手牌替换成对手手牌的复制。」。
    /// 规则出处（Hearthstone Wiki 的 Mindrender Illucia 页，2026-12-20 下载原页读过）：页面 Notes 只剩
    /// 21.3.0.93849 重做前的旧效果（手牌+牌库互换）的裁定，现行效果没有 Rulings，按卡面文本实现。
    /// 读法（写法照秘密通道 SCH_305 的整手收放）：原手牌按手牌顺序收进搁置区（逐张把实体号记在自己身上，
    /// PayloadRules），对手手牌从左到右逐张造实体复制（Entity.FromCard 新实体，记 CREATOR）进手——
    /// 复制在手上就归你用，本回合打出去的就是你的了；回合结束时（TURN_END 触发挂在伊露希亚身上，
    /// 本体离场触发不撤，同 SCH_305 的口径）先把没打掉的复本收走（Generic.LeaveTheGame，离开对局、
    /// 不算死亡），再按收起时的顺序把原手牌放回来（Generic.AddHandPhase，满了按进手块烧掉）；
    /// 这回合里真抽到的牌留在手上，排在原手牌左边。对手手牌为空就空手到回合结束。
    /// 近似（声明）：同一回合打出第二张伊露希亚的叠窗不严格分层——第二张把第一张的复本当原手收起，
    /// 回合结束放回时那几张复本会留下来。复制是卡面定义的新实体，不带走对手牌上的手牌光环/附魔。
    /// </summary>
    internal static class MindrenderIllucia
    {
        private const int BorrowedKey = 59643;    // 借来的复本记在自己身上（key 用自己的 dbfId）
        private const int StashedKey = 59644;     // 收起的原手牌记在另一个载荷键下

        [LeagueCard("SCH_159", 59643, Version = "2a6c2d1435ef")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(BorrowHand) };
        }

        private static void BorrowHand(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var illucia = (IPlayable)source;

            foreach (var held in controller.HandZone.ToArray())
            {
                controller.SetasideZone.Add(controller.HandZone.Remove(held));
                var stored = PayloadRules.StoreCard(illucia, StashedKey, held.Card);
                stored[PayloadRules.Link] = held.Id;
            }

            foreach (var theirs in controller.Opponent.HandZone.ToArray())
            {
                var copy = Entity.FromCard(controller, theirs.Card,
                    new EntityData { [GameTag.CREATOR] = illucia.Id, [GameTag.DISPLAYED_CREATOR] = illucia.Id },
                    controller.SetasideZone);
                Generic.AddHandPhase(controller, copy);
                var entry = PayloadRules.StoreCard(illucia, BorrowedKey, theirs.Card);
                entry[PayloadRules.Link] = copy.Id;
            }

            new Trigger(TriggerType.TURN_END) {
                RemoveAfterTriggered = true,
                SingleTask = new CustomTask(HandsBack)
            }.Activate(illucia, asAncillary: illucia.ActivatedTrigger != null);
        }

        // 回合结束换回：没打掉的复本离开对局；收起的原手牌按原顺序放回。
        private static void HandsBack(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var illucia = (IPlayable)source;
            foreach (var entry in PayloadRules.Entries(illucia, BorrowedKey).ToArray())
            {
                int copyId = entry[PayloadRules.Link];
                PayloadRules.Remove(entry);
                var held = controller.HandZone.FirstOrDefault(p => p.Id == copyId);
                if (held == null) continue;
                // Zone.Add 不会把实体从上一个区挪走（SCH_305 同款坑）：先出手，再离开对局。
                Generic.RemoveFromZone(controller, held);
                Generic.LeaveTheGame(controller, held);
            }
            foreach (var entry in PayloadRules.Entries(illucia, StashedKey).ToArray())
            {
                int storedId = entry[PayloadRules.Link];
                PayloadRules.Remove(entry);
                var setAside = controller.SetasideZone.FirstOrDefault(p => p.Id == storedId);
                if (setAside != null) Generic.AddHandPhase(controller, controller.SetasideZone.Remove(setAside));
            }
        }
    }
}
