using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 阿努布雷坎（RLK_659，dbf 85054）：8 费 7/7 的德鲁伊传说亡灵随从，卡表文本「战吼：获得5点护甲值。在本回合中，你的下
    /// 三个随从牌用护甲值代替法力值来支付。」
    /// 规则出处（Hearthstone Wiki 的 Anub'Rekhan 页，2026-12-19 下载原页读过）：卡面「Battlecry: Gain 5 Armor. Your next 3
    /// minions this turn cost Armor instead of Mana.」；页面没有备注一节，补丁记录读到最后一条是 Patch 26.2.2（2023-05-19）
    /// 护甲从 8 降到 5（25.0.4 还把「本回合所有随从」改成「下三个随从」），按这一版建（卡表就是获得 5 点）。
    /// 获得护甲走引擎的 ArmorTask（5）。
    /// 「下三个随从用护甲支付」走引擎的费用规则（Actions/CostRules）：AddNextCardRule 记一张一次性的支付规则
    /// （CostPaymentKind.Armor、CardType.MINION），CanPay 要求护甲够（护甲不够就出不了牌），CommitPayment 扣护甲、
    /// 不动法力。一次只能挂一张这样的规则——Quote 把所有匹配的规则一起算、一次支付一起消费，挂三张会让第一个随从
    /// 把三张都吃掉——所以用卡表里这张卡自己的附魔 RLK_659e（dbf 86185）当充能载体：挂在控制者身上，计
    /// 数在 TAG_SCRIPT_DATA_NUM_1（3 充能），带「本回合」标签，回合结束随一回合附魔一起清；
    /// 它的 AFTER_PLAY_MINION 触发（TriggerSource.FRIENDLY）在打完每个己方随从后把计数减一、还剩就再挂一张规则
    /// （出牌的支付在前、after-play 在后，所以每个随从吃一张规则正好对上）；计数用完就把附魔撤掉。
    /// 阿努布雷坎自己的那次出牌不算进「下三个」：附魔的创建者（Creator）就是它自己，触发里跳过。
    /// 规则只匹配从手牌打出的随从（CostRules 的 Matches 本来就只看手牌区），被效果召进来的不算；
    /// 规则带本回合的过期号（expiryTurn），回合结束时 CostRules.ExpireTurn 自己清。
    /// 近似：出牌路径上被强行的、不来自手牌的「打出」也走 after-play，会白扣一格充能（引擎里这类出场极少，先记在这里）。
    /// </summary>
    internal static class AnubRekhan
    {
        internal const string ChargeEnchant = "RLK_659e";

        [LeagueCard("RLK_659", 85054, Version = "a3e883952342")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new ArmorTask(5),
                    new CustomTask(Grant))
            };
        }

        // 战吼的授予：护甲到手后挂充能附魔（3 充能）和第一张一次性的护甲支付规则。
        private static void Grant(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId(ChargeEnchant), 3);
            actor.Power.Trigger.Activate(actor);
            CostRules.AddNextCardRule(c, CostPaymentKind.Armor, CardType.MINION, expiryTurn: g.Turn);
        }

        // 充能附魔（RLK_659e，dbf 86185）：「Your next 3 minions this turn cost Armor instead of Mana.」
        // 只作为阿努布雷坎的充能载体出现，自己没有光环效果。
        [LeagueCard("RLK_659e", 86185, Version = "528f99d93fb8")]
        internal static void ConfigureCharge(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(ConsumeCharge)
                }
            };
        }

        // 打完一个己方随从：扣一格充能，还剩就再挂一张规则；用完撤掉附魔。
        private static void ConsumeCharge(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            var actor = (Enchantment)s;
            if (t == null || actor.Creator == null || t.Id == actor.Creator.Id) return;  // 自己的出牌不算
            int left = actor[GameTag.TAG_SCRIPT_DATA_NUM_1] - 1;
            actor[GameTag.TAG_SCRIPT_DATA_NUM_1] = left;
            if (left > 0)
                CostRules.AddNextCardRule(c, CostPaymentKind.Armor, CardType.MINION, expiryTurn: g.Turn);
            else
                actor.Remove();
        }
    }
}
