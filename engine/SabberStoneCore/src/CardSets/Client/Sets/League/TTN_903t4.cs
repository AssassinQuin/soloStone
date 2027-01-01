using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EonarTheLifeBinder
    {

        // 永恒古树（TTN_903t4，dbf 97457）：5 费 5/5 德鲁伊随从，嘲讽（卡表标签），白板。
        [LeagueCard("TTN_903t4", 97457, Version = "527e5f1c458d")]
        internal static void ConfigureAncient(Card card)
        {
            card.Implemented = true;
        }
    }
}
