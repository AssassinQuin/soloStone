using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Anomalize
    {
        internal const int DbfId = 119691;
        private static void Permute(int[] values, int index, List<int[]> result)
        {
            if (index == values.Length) { result.Add(values.ToArray()); return; }
            for (int i = index; i < values.Length; i++)
            {
                (values[index], values[i]) = (values[i], values[index]);
                Permute(values, index + 1, result);
                (values[index], values[i]) = (values[i], values[index]);
            }
        }
    }
}
