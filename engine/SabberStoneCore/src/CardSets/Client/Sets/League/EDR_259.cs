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
        [LeagueCard("EDR_259", 114868, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (c.SecretZone.IsFull) return;
                var spells = c.HandZone.OfType<Spell>().ToArray();
                if (spells.Length == 0) return;
                int cost = spells.Max(p => p.Cost);
                var ties = spells.Where(p => p.Cost == cost).ToArray();
                var chosen = ties[g.Random.Next(ties.Length)];
                var aura = (Spell)Entity.FromCard(c, Cards.FromId("EDR_259e1"),
                    new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                // "cast {0}" is builder 19: tag 2 is the captured spell's entity id, named to its owner only.
                var captured = PayloadRules.Store(aura, CapturedSpell, chosen, PayloadPolicy.Copy | PayloadPolicy.ShowOwner);
                aura[GameTag.TAG_SCRIPT_DATA_NUM_1] = captured.Id;
                c.SetasideZone.Add(c.HandZone.Remove(chosen));
                AuraSpellRules.Install(aura);
            }) };
        }
    }
}
