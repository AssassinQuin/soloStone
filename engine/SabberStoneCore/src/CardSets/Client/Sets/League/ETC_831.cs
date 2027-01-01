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
    internal static partial class ThornmantleMusician
    {
        internal const string Muse = "ETC_831e";

        [LeagueCard("ETC_831", 91494, Version = "c875d6d36a57")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (KeywordRules.Finale(c)) Generic.AddEnchantmentBlock(g, Cards.FromId(Muse), (IPlayable)s, c);
            }) };
        }
    }
}
