using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 占领冷齿矿洞（AV_295）：「抉择：抽取你法力值消耗最低的牌；或者抽取你法力值消耗最高的牌。」
    /// 抉择的两个选项是衍生法术 AV_295a（最低）和 AV_295b（最高），名字按引擎的约定（&lt;ID&gt;a、&lt;ID&gt;b），
    /// 卡表里正好也是这两个编号；效果写在选项牌上，打出时由引擎的抉择分派（Playable.ActivateTask）。
    /// 最低（最高）按当前费用算；并列的有多张时随机抽一张（写法同飞翼焊装）。
    /// </summary>
    internal static class CaptureColdtoothMine
    {
        internal const int DbfId = 70320;
        internal const int LowestDbfId = 70321;
        internal const int HighestDbfId = 70322;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 48c886e52e9b）。
        [LeagueCard("AV_295", 70320, Version = "48c886e52e9b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 抉择牌自己没有效果，效果在两个选项牌上。
            card.Power = new Power();
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5a5d0c86f020）。
        [LeagueCard("AV_295a", 70321, Version = "5a5d0c86f020")]
        internal static void ConfigureLowest(Card card) => ConfigureOption(card, lowest: true);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 0e8ab17ccf8b）。
        [LeagueCard("AV_295b", 70322, Version = "0e8ab17ccf8b")]
        internal static void ConfigureHighest(Card card) => ConfigureOption(card, lowest: false);

        private static void ConfigureOption(Card card, bool lowest)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    IPlayable[] deck = c.DeckZone.ToArray();
                    if (deck.Length == 0) return;
                    int cost = lowest ? deck.Min(p => p.Cost) : deck.Max(p => p.Cost);
                    IPlayable[] tied = deck.Where(p => p.Cost == cost).ToArray();
                    Generic.Draw(c, tied.Length == 1 ? tied[0] : tied[g.Random.Next(tied.Length)]);
                    if (tied.Length > 1) g.OnRandomHappened(true);
                })
            };
        }
    }
}
