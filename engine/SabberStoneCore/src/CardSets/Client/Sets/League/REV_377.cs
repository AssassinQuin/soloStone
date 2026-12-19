using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邀请函信使（REV_377，dbf 79535）：3 费 3/4 的中立普通随从，卡表文本「一张牌从另一个职业被置入你的手牌后，复制它。」
    /// 规则出处（Hearthstone Wiki 的 Invitation Courier 页，2026-12-19 下载原页读过）：卡面「After a card is added to your
    /// hand from another class, copy it.」；页面没有备注一节，没有关于「另一个职业」、中性牌和自己复制自己的裁定，
    /// 补丁记录读到最后一条是 Patch 24.0.0.145077（2022-07-26）Added，之后没有改动。
    /// 触发是引擎的 ZONE（一张牌进入任何区域都发，手牌区的 Add 在进区之后发，事件源就是进区的牌）：
    /// TriggerSource.FRIENDLY 限定进的是信使自己的手牌；条件还要三样——进的是手牌区、职业既不是中性（职业less 的牌
    /// 不算「从另一个职业」来的，读法记在追踪表第 9 节；多职业牌按卡表主职业算）、也不是信使自己复制出去的副本。
    /// 副本打上私有标签 32707（联赛私有标签段，同 TTN_960 的写法）：副本也是一张外职业牌进手，不打标就会复制副本、
    /// 无限复制到手牌满为止——零售没有这种循环，页面也没有这样的记录，读法是自己的复制不再触发自己。
    /// 复制走引擎的 Generic.Copy（手牌到手牌，按官方的复制口径带上附魔；来路照 ProvenancePools.MarkCopy 记 FromHand），
    /// initialize 在进区之前打标（进区路径上 ZONE 触发就会看到这个标）。满手时照引擎惯例烧牌。
    /// 抽牌、被置入、被加进手牌都是同一条 HandZone.Add 的路，都触发。
    /// </summary>
    internal static class InvitationCourier
    {
        /// <summary>信使自己复制出去的副本的私有标签（32707，联赛私有标签段；证明里读它验副本不再触发）。</summary>
        internal const GameTag CourierCopy = (GameTag)32707;

        [LeagueCard("REV_377", 79535, Version = "622d9fa00a6a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.ZONE) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Zone?.Type == Zone.HAND && p[CourierCopy] == 0
                        && p.Card.Class != CardClass.NEUTRAL && p.Card.Class != p.Controller.HeroClass),
                    SingleTask = new CustomTask(CopyAddedCard)
                }
            };
        }

        // 事件源是刚进手牌的那张牌：从手里复制一张进手牌（进区前打上副本标）。
        private static void CopyAddedCard(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(s is Minion courier) || courier.Zone != c.BoardZone) return;
            if (!(t is IPlayable added) || added.Zone != c.HandZone) return;
            Generic.Copy(c, courier, added, Zone.HAND, initialize: copy => copy[CourierCopy] = 1);
        }
    }
}
