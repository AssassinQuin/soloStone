using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 憎恨之翼（ONY_016，dbf 71239）：1 费等级法术。「召唤两只1/1的邪翼蝠。
    /// （当你有5点法力值时升级。）」等级 2（ONY_016t）在 10 点法力时升到等级 3（ONY_016t2）。
    /// 近似：引擎没有法术等级/手牌升级机制，等级在施放那一刻按当前法力水晶数定档：
    /// 10 个以上升满（四只），5 个以上升到等级 2（三只），否则按等级 1（两只）结算。
    /// 邪翼蝠是卡表里的 1/1 代币 BT_922t。手牌/牌库里的那张牌不会变形（差别只在留到
    /// 以后回合打出时还能按当时的法力升档，结果与线上版本几乎一致）。
    /// </summary>
    internal static class WingsOfHate
    {
        internal const int DbfId = 71239;
        internal const string FelwingId = "BT_922t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c61ccc92efd2）。
        [LeagueCard("ONY_016", 71239, Version = "c61ccc92efd2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                // 等级 1/2/3 → 两只/三只/四只。
                int rank = c.BaseMana >= 10 ? 3 : c.BaseMana >= 5 ? 2 : 1;
                new SummonTask(FelwingId, rank + 1).Process(g, c, s, t, k);
            }) };
        }
    }
}
