using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Ebyssian
    {
        [LeagueCard("CATA_553", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            ConfigureDragon(card);
            card.Power.Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card.IsRace(Race.DRAGON)),
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    if (s.Zone == c.HandZone)
                        Generic.ChangeEntityBlock(c, (SabberStoneCore.Model.Entities.IPlayable)s, Cards.FromId("CATA_553t"), true);
                })
            };
        }
    }
}
