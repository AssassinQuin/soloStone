using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灵魂盛宴（BT_427，dbf 56873）：1 费法术。「在本回合中每有一个友方随从死亡，抽一张牌。（抽0张牌）」
    /// 抽牌数就是引擎回合开始时清零的“本回合死掉的友方随从”计数（Controller.NumFriendlyMinionsThatDiedThisTurn）。
    /// 没死过就抽 0 张，也不吃疲劳。
    /// </summary>
    internal static class FeastOfSouls
    {
        internal const int DbfId = 56873;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new DrawTask(c.NumFriendlyMinionsThatDiedThisTurn).Process(g, c, s, t, k)) };
        }
    }
}
