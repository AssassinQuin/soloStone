using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class KerriganQueenOfBlades
    {

        /// <summary>
        /// 幼虫（SC_003t，dbf 113569）：1 费 1/1 的不可收集多职业随从，异虫（卡页 Faction Zerg，全标签 ZERG=1）。
        /// 卡表文本「如果这张牌在你的手牌中，每个回合都会随机变成一张异虫随从牌。」
        /// <para>变身的时机（Hearthstone Wiki 的 Shifter Zerus 页，2026-12-13 下载原页读过；同措辞「Each turn this is in
        /// your hand」的卡）：「Even though the card text reads 'Each turn', Shifter Zerus transforms only at the start of
        /// the possessing player's turn. When drawn, it does not transform immediately but remains as Shifter Zerus until
        /// the start of the player's next turn.」——只在拥有者回合的开始变身，对手的回合不算。机制是引擎原来就有的
        /// （OG_123 的写法）：挂在手牌上的回合开始触发，变身后给 SC_003te，由附魔的同一触发接着变。负责人那一局：对手
        /// 眼里手牌里一直是幼虫，第 23 回合打出去时进战场的是一只异虫随从——变身对对手不可见，引擎里手里那张是什么、
        /// 打出去的就是什么。</para>
        /// <para>池子是「随机的异虫随从」，只数有行为的卡（Larva 页 Generated cards 一节：Zerg minions）；页面备注
        /// 「Larva cannot transform into Hive Queen.」把巢群虫后去掉。今天的池子只有跳虫一张，在 proof 里印出来。
        /// 变身不带身上已有的附魔（Hearthstone Wiki 的 Transform in hand 页：「Cards that transform in hand do not keep
        /// any enchantments when they transform.」），变身含法力值消耗。</para>
        /// </summary>
        [LeagueCard("SC_003t", 113569, Version = "496286c07f25")]
        internal static void ConfigureLarva(Card card)
        {
            card.Implemented = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                TriggerActivation = TriggerActivation.HAND,
                SingleTask = ComplexTask.Create(
                    ShiftIntoRandomZerg(EntityType.SOURCE),
                    new AddEnchantmentTask(Shifting, EntityType.SOURCE)) } };
        }
    }
}
