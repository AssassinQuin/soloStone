using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Ursol
    {
        [LeagueCard("EDR_259e1", 116020, StandardModule = true)]
        internal static void ConfigureAura(Card card) => AuraSpellRules.Declare(card, effect:
            new CustomTask((g, c, s, t, stack) => {
                var capture = PayloadRules.Entries(s, CapturedSpell).SingleOrDefault();
                if (capture == null) return;
                var working = Generic.Copy(c, s, capture, Zone.SETASIDE, preserveCapturedState: true);
                // Only stored snapshots are private; the working cast is an ordinary public actor.
                working[PayloadRules.Stored] = 0;
                new PlayTask(PlayType.SPELL, randTarget: true).Process(g, c, s, null,
                    new TaskStack { Playables = new List<IPlayable> { working } });
            }));
    }
}
