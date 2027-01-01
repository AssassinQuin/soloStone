using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LifebindersGift
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 96146c8df2b3）。
        [LeagueCard("TTN_955", 100093, Version = "6c9ddbcad2f0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 抉择牌自己没有效果，效果在两个选项牌上；选项牌照卡面的顺序声明。
            card.Power = new Power();
            card.ChooseOneOptions = new[] { "TTN_955A", "TTN_955B" };
        }
    }
}
