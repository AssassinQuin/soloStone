using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 手牌锁：一个玩家身上「只能打最左和最右的手牌」的限制。哪张附魔带这个限制，由这张卡自己的文件申报
    /// （HandLockRules.Declare(card)），引擎别处只问这里，不写卡牌 ID。
    /// <para>规则出处（Hearthstone Wiki，2026-12-13 下载原页读过）：</para>
    /// <para>Lock in hand 页：「Lock in hand is an ability that renders a card unable to be played from hand.」；Notes 里
    /// 「Cards that are locked in the hand can still forcibly be put into play by effects like Dirty Rat.」——被效果强行放进
    /// 战场的牌不受影响：这里拦的是从手里打出的动作，召唤不经过它。</para>
    /// <para>公诉人梅尔特拉尼克斯页（页面没有 Notes）：卡面「Battlecry: Your opponent can only play their left- and right-most cards
    /// on their next turn.」——限制只管对手的下一个回合：附魔挂到被限制的玩家身上，控制器就是他自己，他的回合结束触发
    /// 到点把附魔整个撤掉（EitherTurn=false 的 TURN_END 只在附魔控制器自己的回合结束响，Triggers/Trigger.cs 的 Validate）。
    /// 不用回合数记时（PITFALLS：「next turn」不用回合数；对手拿额外回合时到点照样撤）。</para>
    /// <para>读法（页面上没写、按最自然的读法做）：左和右在打出那一刻算——打出一张以后，新的边上的牌就能打；手里只剩
    /// 一两张时每张都在边上；限制期间抽到或加进手牌的牌按它当时的位置算（抽到的牌落在最右，能打）。英雄技能、交易、
    /// 熔锻这类动作不是打出手牌，照常（Options 的出牌清单之外的动作不查这里）。</para>
    /// <para>近似：历史记录里不给中间的牌逐张发 CANT_PLAY 标记——限制记在玩家身上，不在每一张牌上，对局结果不受影响。</para>
    /// </summary>
    public static class HandLockRules
    {
        // 键是附魔卡的 AssetId（dbfId），登记表加载时写一次，对局之间不变。写法同 FamilyRules.Declare。
        private static readonly System.Collections.Generic.HashSet<int> Declared = new System.Collections.Generic.HashSet<int>();

        /// <summary>附魔卡在自己的 Configure 里申报：它挂在谁身上，谁就只能打最左和最右的手牌。</summary>
        public static void Declare(Card card) => Declared.Add(card.AssetId);

        private static bool Holds(Controller controller) =>
            controller.AppliedEnchantments?.Any(e => Declared.Contains(e.Card.AssetId)) == true;

        /// <summary>controller 现在能不能把这张手牌打出去：限制挂在身上时，只有最左和最右的两张可以（位置在打出那一刻算）。</summary>
        public static bool BlocksPlay(Controller controller, IPlayable card) =>
            card != null && card.Zone == controller.HandZone && Holds(controller)
            && card.ZonePosition > 0 && card.ZonePosition < controller.HandZone.Count - 1;

        /// <summary>把限制装到 locked 身上：附魔的控制器就是被限制的玩家，挂上时点亮它自己的到期触发。</summary>
        public static void Restrict(Controller locked, IPlayable source, string enchantmentId)
        {
            if (locked == null || locked.Game != source?.Game) throw new ArgumentException("Invalid hand-lock source.");
            var actor = Enchantment.GetInstance(locked, source, locked, Cards.FromId(enchantmentId));
            actor.Power.Trigger?.Activate(actor);
        }

        /// <summary>附魔卡自己的到期触发：被限制的玩家回合结束时把附魔整个撤掉（它没有数值效果，只做这一件事）。</summary>
        public static Trigger Expiry() => new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task };
    }
}
