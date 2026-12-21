using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 银蛇（WW_808，dbf 100172）：3 费 2/3 的猎人普通野兽随从，卡表文本「突袭。剧毒。快枪：在本回合中获得免疫。」
    /// 突袭、剧毒来自定义标签；快枪（KeywordRules.Quickdraw）成立时给自己挂 WW_808e（本回合免疫，卡表带 TAG_ONE_TURN_EFFECT，
    /// 回合结束撤掉）。
    /// </summary>
    internal static class SilverSerpent
    {
        internal const int DbfId = 100172;

        [LeagueCard("WW_808", DbfId, Version = "ac754930d949")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Conditional(new SelfCondition(me => KeywordRules.Quickdraw(me)),
                    new AddEnchantmentTask("WW_808e", EntityType.SOURCE))
            };
        }
    }
}
