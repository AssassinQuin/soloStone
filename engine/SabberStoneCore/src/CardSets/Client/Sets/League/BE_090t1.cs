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
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Kithix
    {
        [LeagueCard("BE_090t1", 130669, StandardModule = true)]
        internal static void Famine(Card card) => ObjectiveRules.Declare(card, 2, new CustomTask((g,c,s,t,stack) => {
            for (int i=0;i<5 && g.State != State.COMPLETE;i++) { Generic.DrawFrom(c,c.Opponent);g.DeathProcessingAndAuraUpdate(); }
        }));
    }
}
