using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BeaststalkerTavish
    {

        // AV_113t3t2「蛇」（dbf 75069）：2 费 2/2 野兽，白板衍生随从。
        [LeagueCard("AV_113t3t2", 75069, Version = "fad0ad59bd0f")]
        internal static void ConfigureSnake(Card card)
        {
            card.Implemented = true;
        }
    }
}
