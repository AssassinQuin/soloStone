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
    internal static partial class NespirahEnthralled
    {
        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Random(CardType.MINION, race: Race.NAGA);
        private static Trigger Fel(ISimpleTask task) => new Trigger(TriggerType.AFTER_CAST) {
            TriggerSource = TriggerSource.FRIENDLY,
            Condition = new SelfCondition(p => p is Spell && p.Card[GameTag.SPELL_SCHOOL] == 7),
            SingleTask = task
        };
    }
}
