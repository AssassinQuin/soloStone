using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AshalonRidgeGuardian
    {
        internal static readonly string[] Adaptations = { "UNG_999t2", "UNG_999t3", "UNG_999t4", "UNG_999t5", "UNG_999t6",
            "UNG_999t7", "UNG_999t8", "UNG_999t10", "UNG_999t13", "UNG_999t14" };
        private static void Apply(Enchantment memory, Minion minion) => Generic.AddEnchantmentBlock(minion.Game,
            Cards.FromId(Cards.FromAssetId(memory.ScriptTag1).Id + "e"), memory, minion);
    }
}
