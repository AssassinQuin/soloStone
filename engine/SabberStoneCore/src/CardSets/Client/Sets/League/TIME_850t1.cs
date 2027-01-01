using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LoGoshBloodFighter
    {
        [LeagueCard("TIME_850t1", 119454, StandardModule = true)]
        internal static void ConfigureValeera(Card card)
        { card.Implemented = true; card.Power = new Power { DeathrattleTask = Deathrattle(2) }; }
    }
}
