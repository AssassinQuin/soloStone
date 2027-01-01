using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class VolcanicThrasher
    {
        [LeagueCard("TLC_223", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                bool kindred = KindredRules.Match((IPlayable)s);
                // Native draw impact needs a typed source before the drawn actor's SHOW.
                if (g.History) g.PowerHistory.Add(new PowerHistoryMetaData { Type = MetaDataType.TARGET, Info = new List<int> { s.Id } });
                var drawn = new EffectContext(g, c.Id, s.Id).DrawWhere(p => p.Card.Type == CardType.SPELL
                    && (p.Card[GameTag.SPELL_SCHOOL] == 2 || LegacyFireSpells.Contains(p.Card.AssetId)));
                int repeats = kindred ? KindredRules.BeginMatchedClause((IPlayable)s) : 0;
                for (int i = 0; i < repeats && drawn != null; i++) Generic.AddEnchantmentBlock(g, Cards.FromId("TLC_223e"), (IPlayable)s, drawn);
            }) };
        }
    }
}
