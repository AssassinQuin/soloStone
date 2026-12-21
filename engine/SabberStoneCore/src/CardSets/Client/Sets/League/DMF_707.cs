using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 鱼人魔术师（DMF_707，dbf 61229）：3 费 3/4 的萨满史诗鱼人随从，卡表文本「在一个友方鱼人死亡后，随机将一张传说随从牌置入你的手牌。」
    /// 触发走 DEATH（触发器收到的 sender 是死掉的随从），TriggerSource.FRIENDLY 与 IsRace(Race.MURLOC) 只让友方鱼人通过；
    /// 效果是 RandomCardTask（当前对局池里可收集的传说随从，所有职业）加 AddStackTo(HAND)。手牌满时按引擎的手牌路径烧掉。
    /// </summary>
    internal static class MurlocMagician
    {
        internal const int DbfId = 61229;

        [LeagueCard("DMF_707", DbfId, Version = "5f76e13c94fc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.DEATH) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsRace(Race.MURLOC),
                    SingleTask = ComplexTask.Create(
                        new RandomCardTask(CardType.MINION, CardClass.INVALID, rarity: Rarity.LEGENDARY),
                        new AddStackTo(EntityType.HAND))
                }
            };
        }
    }
}
