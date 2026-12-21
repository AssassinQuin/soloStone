using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 米达的碎片（ONY_028t，dbf 71255）：6 费法术，「抽到时施放：召唤米达，纯净圣光。」
    /// 卡表精简行没带 CASTSWHENDRAWN 标签，这里点亮；TopdeckTask 召唤一张新的米达（ONY_028）。
    /// </summary>
    internal static class FragmentOfMida
    {
        [LeagueCard("ONY_028t", 71255, Version = "832774963aeb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;
            card.Power = new Power { TopdeckTask = new SummonTask("ONY_028") };
        }
    }
}
