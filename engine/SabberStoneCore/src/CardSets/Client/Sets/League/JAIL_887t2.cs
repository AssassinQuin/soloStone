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
    internal static partial class ZuramatsPrison
    {
        [LeagueCard("JAIL_887t2", 126499, StandardModule = true)]
        internal static void Zuramat(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var entries = PayloadRules.Entries(s, Discards);
                    if (entries.Length == 0) return;
                    var entry = entries[g.Random.Next(entries.Length)];
                    var definition = entry.Card;
                    PayloadRules.Remove(entry);
                    var replay = Entity.FromCard(c, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id }, c.SetasideZone);
                    AutoPlayRules.Play(replay, s);
                })
            } };
        }
    }
}
