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
        [LeagueCard("TIME_810t2", 119169, StandardModule = true)]
        internal static void ConfigureFuture(Card card) => ConfigureStage(card, 2, null);
    }
}
