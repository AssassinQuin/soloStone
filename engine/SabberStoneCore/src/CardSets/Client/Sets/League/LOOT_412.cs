using SabberStoneCore.Enums;
using SabberStoneCore.Conditions;
using SabberStoneCore.Actions;
using SabberStoneCore.Triggers;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    // 狗头人幻术师（LOOT_412，dbf 45936）：3 费 3/5 中立稀有随从，卡表文本
    // 「亡语：从你的手牌中召唤一个随从，并将其属性值变为 1/1。」
    // 上游套件是旧文案「召唤一个 1/1 的复制」（RandomTask 后 CopyTask，原牌留在手里）；
    // 现卡面召的是手牌里那只本体：RandomTask 后走 SummonTask（SummonTask 自己把非战场实体
    // 先从手牌摘出，见任务内注释），再挂 LOOT_412e 的 1/1 附魔，和旧的定值附魔同一张。
    internal static class KoboldIllusionist
    {
        [LeagueCard("LOOT_412", 45936, Version = "6dd0b8bf6230", UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                DeathrattleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsMinion),
                    new RandomTask(1, EntityType.STACK),
                    new SummonTask(SummonSide.DEATHRATTLE),
                    new AddEnchantmentTask("LOOT_412e", EntityType.STACK))
            };
        }
    }
}
