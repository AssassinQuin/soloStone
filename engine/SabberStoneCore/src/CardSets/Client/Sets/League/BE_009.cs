using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class MastermindYoggSaron
    {
        [LeagueCard("BE_009",DbfId, StandardModule = true, Version = "39dcf8dc8d93")]
        internal static void Configure(Card card)
        {
            _ = Abilities;
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => AutonomousTurnRules.Grant(c,(IPlayable)s)) };
        }
    }
}
