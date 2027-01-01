using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class TitanographerOsk
    {
        [LeagueCard("TTN_721t2e2",98337, StandardModule = true)]
        internal static void Helper13(Card card) { Token(card); card.Power=new Power { Enchant=new Enchant(Effects.Health_N(3),Effects.CantBeTargetedBySpellsAndHeroPowers) }; }
    }
}
