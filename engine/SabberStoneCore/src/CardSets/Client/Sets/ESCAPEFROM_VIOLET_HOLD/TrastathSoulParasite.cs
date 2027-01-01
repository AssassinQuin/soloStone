using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TrastathSoulParasite
    {
        internal const int DbfId = 126222;
        [LeagueCard("JAIL_721", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.MINIONS,
                Condition = new SelfCondition(p => p.Card.IsRace(Race.DEMON)),
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    if (t is Minion demon)
                        Generic.AddEnchantmentBlock(g, Cards.FromId("JAIL_721e"), (IPlayable)s,
                            (IPlayable)s, demon.AttackDamage, demon.Health);
                })
            } };
        }

        [LeagueCard("JAIL_721e", 131257, StandardModule = true)]
        internal static void ConfigureStats(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(0)) { UseScriptTag = true } };
        }
    }
}
