using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MistahVistah
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9bd183fff7f3）。
        [LeagueCard("VAC_519", 105893, Version = "9bd183fff7f3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                    // 脚本位 1 是倒数，脚本位 2 是出牌记录的起点（战吼结算时这张随从已经记在记录里）。
                    Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_519t3"), (IPlayable)s, c, Turns, c.PlayHistory.Count))
            };
        }
    }
}
