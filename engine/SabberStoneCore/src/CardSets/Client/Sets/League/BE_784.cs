using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class YshaarjTitanBane
    {
        [LeagueCard("BE_784",DbfId, StandardModule = true)]
        internal static void Configure(Card card) {
            _ = Abilities;
 card.Implemented = true; card.ConsumesHistory = true;
            card.PoweredUpWhen(Ready);
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1,Remaining);
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                if (Paid((IPlayable)s) >= 30) Generic.AddEnchantmentBlock(g,Cards.FromId("BE_784e"),(IPlayable)s,s);
            }) };
        }
    }
}
