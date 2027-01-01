using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ResistanceAura
    {
        [LeagueCard("TTN_851", 98053, StandardModule = true, Version = "d24ce031259d")]
        internal static void Configure(Card card) => AuraSpellRules.Declare(card, 2, AuraSpellClock.EnemyEnd,
            aura: new Aura(AuraType.OP_HAND, "TTN_851e") {
                Condition = SelfCondition.IsSpell
            });
    }
}
