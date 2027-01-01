using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Standard
{
    public static partial class DormantCardsGen
    {
        public static void AddAll(Dictionary<string, CardDef> cards)
        {
            Define_EDR_469(cards);
            Define_EDR_469e(cards);
        }
    }
}
