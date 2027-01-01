using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SoulImmolation
    {
        internal const GameTag Upgrades = (GameTag)31293;
        internal static bool UpgradedCondition(IPlayable source) => source.Controller.Hero.HeroPower.Card.Id == "JAIL_EVENT_101hp";
    }
}
