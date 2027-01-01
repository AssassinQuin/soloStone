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
        [LeagueCard("BE_784t2e",131856, StandardModule = true)]
        internal static void Might(Card card) {
            Token(card); card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0),Effects.Health_N(0)) { UseScriptTag = true } };
        }
    }
}
