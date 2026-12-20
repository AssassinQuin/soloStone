using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 裂盾一击（AV_108）：「对所有随从造成 $5 点伤害。你每有 1 点护甲值，本牌的法力值消耗便减少（1）点。」
    /// 伤害吃法强。费用修饰是 AdaptiveCostEffect，减去的数就是英雄当前的护甲值（费用最低到 0）；
    /// 护甲在每次光环更新时重算，所以手里握着它时护甲增减，费用跟着变。
    /// </summary>
    internal static class ShieldShatter
    {
        internal const int DbfId = 67193;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d561e45043e2）。
        [LeagueCard("AV_108", 67193, Version = "d561e45043e2")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor),
                PowerTask = new DamageTask(5, EntityType.ALLMINIONS, true)
            };
        }
    }
}
