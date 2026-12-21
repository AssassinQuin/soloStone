using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 少年惯偷（SCH_708，dbf 59914）：2 费 3/1 的中立普通随从，卡表文本「潜行，亡语：将一个3/1并具有潜行的幽灵置入你的手牌。」
    /// 潜行来自定义标签 STEALTH；亡语把鬼灵惯偷 SCH_708t（3/1 潜行）置入手牌（AddCardTo，手满照引擎的手牌路径烧掉）。
    /// </summary>
    internal static class SneakyDelinquent
    {
        internal const int DbfId = 59914;

        [LeagueCard("SCH_708", DbfId, Version = "c72606c9eeb0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo("SCH_708t", EntityType.HAND) };
        }
    }
}
