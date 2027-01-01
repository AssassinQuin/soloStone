using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DemonicStudies
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 09ba0268d2e8）。
        [LeagueCard("SCH_158", 59628, Version = "fdeffed3f949")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                new DiscoverThenContinueTask(DemonPool(), recipeDbfId: DbfId),
                TakeChosen) };
        }
    }
}
