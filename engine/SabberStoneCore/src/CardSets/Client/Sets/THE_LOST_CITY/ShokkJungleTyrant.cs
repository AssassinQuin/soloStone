using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ShokkJungleTyrant
    {
        internal static OfflinePoolFilter Filter(int attack) => new OfflinePoolFilter(
            classMode: PoolClassMode.Any, type: CardType.MINION, race: Race.BEAST, exactAttack: attack);
    }
}
namespace SabberStoneCore.CardSets.Client
{
    internal static class B16C16Pools
    {
        [OfflinePool("TLC_830t", 117673)]
        internal static PoolRequirement[] Declare() => new[] {8,6,4}.Select(attack =>
            new PoolRequirement("shokk-attack-" + attack, Sets.ShokkJungleTyrant.Filter(attack), new[] {"HUNTER"})).ToArray();
    }
}
