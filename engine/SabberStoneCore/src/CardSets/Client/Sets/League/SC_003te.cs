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
        /// 变形幼虫（SC_003te，dbf 113571）：卡表文本「随机变成一张异虫随从牌。」变过身的卡靠它接着
        /// 每个拥有者回合的开始再变（写法同 OG_123e）；打出时附魔随打出摘掉（RemoveWhenPlayed），变身的能力就没了
        /// （Shifter Zerus 页：「the transformation ability lost」）。
        /// </summary>
        [LeagueCard("SC_003te", 113571, Version = "166155afcc14")]
        internal static void ConfigureShifting(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1) { RemoveWhenPlayed = true },
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = ComplexTask.Create(
                        ShiftIntoRandomZerg(EntityType.TARGET),
                        new AddEnchantmentTask(Shifting, EntityType.TARGET)) } };
        }
    }
}
