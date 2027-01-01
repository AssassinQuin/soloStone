using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SandsOfTime
    {
        [LeagueCard("TIME_EVENT_999t", 122549, StandardModule = true)]
        internal static void Rewound(Card card) => ConfigureSpell(card);
    }
}
