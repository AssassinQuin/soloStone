// 天才米米尔隆（TTN_920）单卡行为文件：打机械随从后随机获取一张小工具。
// 挂钩点：LeagueCardAttribute 自动登记；六个小工具与四个附魔的行为在各自的单卡文件
// （TTN_920t5..t10.cs、TTN_920e1/e2/t6e1/t7e.cs），本文件只声明本体与它们共用的目标需求字典。
using System.Collections.Generic;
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
    /// 天才米米尔隆（TTN_920，dbf 97078）：3 费 2/5 机械传说随从。
    /// 卡面文本「在你使用一张机械牌后，随机获取一张米米尔隆的小工具。」。
    /// 规则出处（Hearthstone Wiki 的 Mimiron, the Mastermind 页）：页面没有备注一节，按卡面文本实现；
    /// 卡面机制标签 Generate + 「Triggered effect - after you play a minion」，关联牌列了 6 张小工具
    /// （TTN_920t5..t10，dbf 97690..97695）——零售卡表里 TTN_920t4 不存在，池子就是这 6 张。
    /// 读法：AFTER_PLAY_MINION 触发器（打完整个出牌块、战吼结算完之后发，sender 是刚打出的随从），
    /// 机械判 SelfCondition.IsMech 族口径（卡表 CARDRACE），从 6 张小工具里等概率取一张进手（手牌满烧掉）。
    /// 「本方打出的机械」包括机械衍生牌；效果打出的随从（召唤）不算「使用」。
    /// 小工具与支持的附魔（TTN_920e1/e2/t6e1/t7e）的数字行都在 facts：行为与目标需求声明在各自的
    /// 单卡文件（冷却液挂 TTN_920e2；隐形力场限友方随从、挂 TTN_920e1+t6e1；交换限任意随从、
    /// 配 TTN_920t7e；喇叭给嘲讽圣盾；倒带器收回手牌；利刃无目标随机敌人 3 点）。
    /// </summary>
    internal static class MimirontheMastermind
    {
        private const string CoolantId = "TTN_920t5";
        private const string CloakfieldId = "TTN_920t6";
        private const string SwitchId = "TTN_920t7";
        private const string HornId = "TTN_920t8";
        private const string RewinderId = "TTN_920t9";
        private const string BladesId = "TTN_920t10";

        [LeagueCard("TTN_920", 97078, Version = "9106f6c5d25b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                // 战吼位补刀：打出本体自己（本体也是机械）时给 gadget。AFTER_PLAY_MINION 的序列验证
                // （PlayMinionCore 开头）发生在触发实例重激活之前——打出自己时 HAND 触发被 zone 转换
                // Remove、PLAY 新实例错过这次验证（Zone.cs 无差别 ActivatedTrigger?.Remove()），事件
                // 对它不 fire；战吼位在同序列里直接给，事件触发的新实例恰好不重复。
                PowerTask = new CustomTask((g, c, s, t, stack) => GiveGadget(g, c, s, (IPlayable)s, stack)),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(GiveGadget)
                }
            };
            // 六个小工具与四个附魔的行为装载在它们各自的单卡文件（TTN_920t5..t10、e1/e2/t6e1/t7e）。
        }

        private static void GiveGadget(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion played) || !played.Card.IsRace(Race.MECHANICAL)) return;
            Card gadget = Gadgets[g.Random.Next(Gadgets.Length)];
            var copy = Entity.FromCard(c, gadget,
                new EntityData { [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
            Generic.AddHandPhase(c, copy);
        }

        // 小工具池：零售卡表 6 张（TTN_920t5..t10），等概率随机。
        private static Card[] Gadgets => new[] { Coolant, Cloakfield, Switch, Horn, Rewinder, Blades };

        // 目标需求（卡表行不导出 reqs）：交换/喇叭/倒带器的「任意随从」字典——三个单卡文件共用，留在这里 internal。
        internal static readonly Dictionary<PlayReq, int> AnyMinionTarget = new Dictionary<PlayReq, int> {
            { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
        };

        // 冷却液（TTN_920t5，dbf 97690）：0 费法术，「你打出的下一张牌本回合费用减 2」；行为读点在 TTN_920t5.cs。
        private static Card Coolant => Cards.FromId(CoolantId);

        // 隐形力场（TTN_920t6，dbf 97691）：1 费法术，指定一个友方随从：+3 攻击（永久），潜行到你的下个回合；行为读点在 TTN_920t6.cs。
        private static Card Cloakfield => Cards.FromId(CloakfieldId);

        // 交换（TTN_920t7，dbf 97692）：1 费法术，「选两个随从，互换属性」；行为读点在 TTN_920t7.cs。
        private static Card Switch => Cards.FromId(SwitchId);

        // 喇叭（TTN_920t8，dbf 97693）：1 费法术，一个随从获得嘲讽与圣盾；行为读点在 TTN_920t8.cs。
        private static Card Horn => Cards.FromId(HornId);

        // 倒带器（TTN_920t9，dbf 97694）：1 费法术，一个随从移回拥有者的手牌；行为读点在 TTN_920t9.cs。
        private static Card Rewinder => Cards.FromId(RewinderId);

        // 利刃（TTN_920t10，dbf 97695）：1 费法术，「造成 3 点伤害」，无目标随机敌人；行为读点在 TTN_920t10.cs。
        private static Card Blades => Cards.FromId(BladesId);
    }
}
