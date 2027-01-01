// 艾雅，玉莲帮主（JAIL_504）在开局声明后手，战吼替换幸运币。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AyaLotusKingpin
    {
        internal static readonly string[] Ingredients = { "CFM_621t2", "CFM_621t3", "CFM_621t4", "CFM_621t5",
            "CFM_621t6", "CFM_621t8", "CFM_621t9", "CFM_621t10", "CFM_621t37" };
        internal static OfflinePoolFilter Demons => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DEMON);
        [OfflinePool("JAIL_504", 125989)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("kabal-potion-demon", Demons, new[] { "ROGUE" }) };
 private static void Mark(Card card) { card.Implemented = true; }
    }
}
