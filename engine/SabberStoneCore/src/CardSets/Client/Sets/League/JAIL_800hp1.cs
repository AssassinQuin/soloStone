using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MugZee
    {
        [LeagueCard("JAIL_800hp1", 127468, StandardModule = true)]
        internal static void Mug(Card card)
        {
 card.Implemented = true; card.ConsumesHistory = true;
            card.Power = new Power();
            // 被动英雄技能：不可主动施放（HeroPower.IsPassiveHeroPower 按声明判定）。
            Actions.PassiveHeroPowerRules.Mark(card);
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, MugRemaining);
        }
    }
}
