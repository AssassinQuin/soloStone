using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ReanimateTheTerror
    {
        [LeagueCard("TLC_433", 117427, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            QuestDefinition.Register(new QuestDefinition(117427, 15, QuestRewardKind.CardToHand, "TLC_433t"));
            QuestRules.RegisterCorpseSpend(117427);
            card.Power = new Power();
        }
    }
}
