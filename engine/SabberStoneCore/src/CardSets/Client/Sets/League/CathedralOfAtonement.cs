using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 赎罪教堂（REV_290）：地标（耐久来自卡表）。激活时「使一个随从获得 +2/+1。抽一张牌。」
    /// 目标随从走地标的激活目标（LocationTargetKind.Minion），+2/+1 是宽赦（REV_290e）的附魔，然后抽一张牌。
    /// 耐久消耗和激活规则由 LocationRules 自己做（照粘液虚空之室的写法）。
    /// </summary>
    internal static class CathedralOfAtonement
    {
        internal const int DbfId = 82310;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 df7384d1428e）。
        [LeagueCard("REV_290", 82310, Version = "df7384d1428e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.Minion,
                Task = ComplexTask.Create(new AddEnchantmentTask("REV_290e", EntityType.TARGET), new DrawTask(1)) } };
        }

        /// <summary>+2/+1 的附魔。</summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2f7bb8226da2）。
        [LeagueCard("REV_290e", 82312, Version = "2f7bb8226da2")]
        internal static void ConfigureBuff(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) };
        }
    }
}
