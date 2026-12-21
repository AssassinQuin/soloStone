using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 米达，纯净圣光（ONY_028，dbf 71254）：6 费 4/6 的牧师传说随从，卡表文本「圣盾，吸血，亡语：将一块碎片洗入你的牌库。
    /// 抽到碎片时，重新召唤米达。」圣盾、吸血来自定义标签；亡语把米达的碎片 ONY_028t 洗进牌库（AddCardTo DECK）。
    /// </summary>
    internal static class MidaPureLight
    {
        internal const int DbfId = 71254;

        [LeagueCard("ONY_028", DbfId, Version = "fe3936f9328b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo("ONY_028t", EntityType.DECK) };
        }
    }
}
