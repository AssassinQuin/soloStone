using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雷达探测（TSC_079）：「扫描你牌库底的5张牌。抽取探测到的机械牌，然后洗混你的牌库。」
    /// 牌库底 5 张 = DeckZone 下标 0 到 4（下标 0 是最底下的那张，和液压压裂同一种读法），牌库不足 5 张就看现有的。
    /// 先把这 5 张记下来再抽：其中机械牌（主种族或第二种族是机械）逐张走 Generic.Draw 抽原实体（算抽牌，
    /// 手牌满就烧掉）；然后洗牌库（DeckZone.Shuffle）。「扫描」本身只是给玩家看，引擎里没有要结算的效果。
    /// </summary>
    internal static class RadarDetector
    {
        internal const int DbfId = 76250;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7c97ae6f2e34）。
        [LeagueCard("TSC_079", 76250, Version = "7c97ae6f2e34")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                foreach (IPlayable bottom in c.DeckZone.Take(5).ToArray())
                    if (bottom.Card.IsRace(Race.MECHANICAL)) Generic.Draw(c, bottom);
                c.DeckZone.Shuffle();
            }) };
        }
    }
}
