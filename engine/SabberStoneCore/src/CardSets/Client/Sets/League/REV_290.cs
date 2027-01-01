using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CathedralOfAtonement
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 df7384d1428e）。
        [LeagueCard("REV_290", 82310, Version = "ea4801484ec6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.Minion,
                Task = ComplexTask.Create(new AddEnchantmentTask("REV_290e", EntityType.TARGET), new DrawTask(1)) } };
        }
    }
}
