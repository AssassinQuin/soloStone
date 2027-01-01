using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class FromTheDepths
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 853f8f83ae45）。
        [LeagueCard("TSC_940", 72588, Version = "853f8f83ae45")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                ReduceBottomFive, DredgeRules.Choose(), DredgeRules.PutOnTop()) };
        }
    }
}
