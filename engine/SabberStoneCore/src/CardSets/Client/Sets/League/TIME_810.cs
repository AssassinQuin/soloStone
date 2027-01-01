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
        [LeagueCard("TIME_810", DbfId, StandardModule = true)]
        internal static void Configure(Card card) => ConfigureStage(card, 0, "TIME_810t1");
    }
}
