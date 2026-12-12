using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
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
    /// 刺鬃乐师（ETC_831，dbf 91494）：1 费 1/3 野猪人。「压轴：你召唤的下一只野兽获得+1/+1。」
    /// 这是打出时的效果（卡表的行里没有战吼标签，Wiki 的卡面文本也没有战吼），放在战吼的位置：只有从手牌打出时跑。
    /// 压轴成立就把刺鬃缪斯（ETC_831e）挂到自己英雄上（写法同血帆甲板兵 BloodsailDeckhand）；缪斯带一个召唤后触发，
    /// 来源是友方、被召唤的是野兽才跑，给那只野兽+1/+1，然后移除自己。
    /// </summary>
    internal static class ThornmantleMusician
    {
        internal const string Muse = "ETC_831e";

        [LeagueCard("ETC_831", 91494, Version = "02d766a08726")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (KeywordRules.Finale(c)) Generic.AddEnchantmentBlock(g, Cards.FromId(Muse), (IPlayable)s, c);
            }) };
        }

        // 刺鬃缪斯（ETC_831e）：挂在英雄上，你召唤的下一只野兽获得+1/+1。
        // 触发器的 Condition 拿到的是事件源（被召唤的随从）；触发器任务里的目标是那一只。
        [LeagueCard("ETC_831e", 91501, Version = "9a4f57b0654e")]
        internal static void ConfigureMuse(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(source => source is Minion summoned && summoned.IsRace(Race.BEAST)),
                    RemoveAfterTriggered = true,
                    SingleTask = new ApplyEffectTask(EntityType.TARGET, Effects.Attack_N(1), Effects.Health_N(1))
                }
            };
        }
    }
}
