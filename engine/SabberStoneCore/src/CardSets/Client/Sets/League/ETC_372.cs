using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 掌声雷动（ETC_372，dbf 92340）：2 费法术。「抽一张牌。你每控制一个不同类型的随从，重复一次。」
    /// 数的是你控制的随从里出现了几种类型（Card.Races，双种族的两个种族都算，没有种族的随从不占类型）：
    /// 先抽一张，再每种类型重复一次，所以总共抽 1 + 类型数 张。照常吃手牌上限（烧牌）和疲劳。
    /// 卡牌维基（Roaring_Applause 页）记着这张卡的老文本是 "Repeat for each minion type you control"，
    /// 新文本改成 "of a different type"，玩家社区的结论都是“每种类型只算一次，不是每个随从”。
    /// </summary>
    internal static class RoaringApplause
    {
        internal const int DbfId = 92340;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8003b85f0a2d）。
        [LeagueCard("ETC_372", 92340, Version = "8003b85f0a2d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var types = new HashSet<Race>();
                foreach (var minion in c.BoardZone.Interactable)
                    foreach (var race in minion.Card.Races) types.Add(race);
                for (int i = 0; i <= types.Count; i++)
                    Generic.Draw(c);
            }) };
        }
    }
}
