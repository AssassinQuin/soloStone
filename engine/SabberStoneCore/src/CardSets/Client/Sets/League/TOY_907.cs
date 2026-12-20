using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 安全护目镜（TOY_907）：「获得6点护甲值。如果你没有护甲值，本牌的法力值消耗为（0）点。」
    /// 费用修饰是 AdaptiveCostEffect：没有护甲时减去本卡的全部费用（也就是 0 费），有护甲时不减。
    /// 护甲在每次光环更新时重算：手里握着它时得了护甲，费用回到 2。
    /// </summary>
    internal static class SafetyGoggles
    {
        internal const int DbfId = 102407;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ef87adb31b50）。
        [LeagueCard("TOY_907", 102407, Version = "ef87adb31b50")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor == 0 ? p.Card.Cost : 0),
                PowerTask = new ArmorTask(6)
            };
        }
    }
}
