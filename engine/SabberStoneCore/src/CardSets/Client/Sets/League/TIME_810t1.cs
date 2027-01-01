using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class PastSilvermoon
    {
        [LeagueCard("TIME_810t1", 119168, StandardModule = true)]
        internal static void ConfigurePresent(Card card) => ConfigureStage(card, 1, "TIME_810t2");
    }
}
