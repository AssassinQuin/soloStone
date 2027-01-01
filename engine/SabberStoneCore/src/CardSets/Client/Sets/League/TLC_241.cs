using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class IdoOfTheThreshfleet
    {
        [LeagueCard("TLC_241", 117951, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.RetainedSpellId = "TLC_241t"; // 自己发出的留手法术：引擎按这个声明找供给者，不点名卡牌 ID。
        }
    }
}
