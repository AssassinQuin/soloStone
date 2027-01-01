using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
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
    internal static partial class GennCursedKing
    {
        internal static void Refresh(Controller c)
        {
            List<IPlayable> found = null;
            for (int i = 0; i < c.HandZone.Count; i++)
                if (c.HandZone[i].Card.Id == "CATA_615") (found ??= new List<IPlayable>()).Add(c.HandZone[i]);
            if (found == null) return;
            foreach (var card in found)
            {
                var rest = c.HandZone.Where(p => p != card).Select(p => p.Cost % 2).Distinct().ToArray();
                if (rest.Length > 1) continue;
                // Rebase definition stats, then replay only retained attachment stat layers.
                var attachments = card.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>();
                Generic.ChangeEntityBlock(c, card, Cards.FromId("CATA_615t"), false);
                var minion = (Minion)card;
                minion.AttackDamage = card.Card.ATK; minion.BaseHealth = card.Card.Health;
                foreach (var attachment in attachments)
                    if (attachment.Card.Power?.Enchant is Enchant enchant)
                        for (int i = 0; i < enchant.Effects.Length; i++)
                        {
                            var effect = enchant.Effects[i];
                            if (effect.Tag != GameTag.ATK && effect.Tag != GameTag.HEALTH) continue;
                            if (enchant.UseScriptTag && i < 2) effect = effect.ChangeValue(i == 1 && attachment.ScriptTag2 >= 0 ? attachment.ScriptTag2 : attachment.ScriptTag1);
                            effect.ApplyTo(card);
                        }
            }
        }
    }
}
