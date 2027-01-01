using SabberStoneCore.Conditions;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.CardSets.Client;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class OddMap
    {
        [LeagueCard("TLC_824e", 117597, StandardModule = true)]
        internal static void ConfigureMarker(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                OwnerCondition = new SelfCondition(owner => owner.Game.CurrentEventData?.EventSource?.Id == PayloadRules.Entries(owner, 1).SingleOrDefault()?[PayloadRules.Value]),
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var effect = (Enchantment)s;
                    var offers = PayloadRules.Entries(effect, 2).Select(e => e.Card).Distinct().ToArray();
                    var creator = effect.Creator;
                    effect.Remove();
                    if (t is Minion minion && minion.Untouchable || offers.Length == 0) return;
                    Generic.CreateChoiceCards(c, creator, null, ChoiceType.GENERAL, ChoiceAction.HAND, offers, null);
                    var choice = c.Choice;
                    while (choice.NextChoice != null) choice = choice.NextChoice;
                    foreach (int offer in choice.Choices) g.IdEntityDic[offer][Generic.PrivateDecisionOfferTag] = c.PlayerId;
                })
            } };
        }
    }
}
