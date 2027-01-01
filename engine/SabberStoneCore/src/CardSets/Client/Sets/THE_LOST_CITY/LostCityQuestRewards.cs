using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LostCityQuestRewards
    {
 private static void Supported(Card card) { card.Implemented = true; }
        internal static OfflinePoolFilter Murlocs() => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.MURLOC);
    }
}
namespace SabberStoneCore.CardSets.Client
{
    internal static class B15QuestClosurePools
    {
        [OfflinePool("UNG_942t", 41498)]
        internal static PoolRequirement[] Declare() => new[] {
            new PoolRequirement("quest-reward-murlocs", Sets.LostCityQuestRewards.Murlocs(), new[] { "SHAMAN" })
        };
    }
}
