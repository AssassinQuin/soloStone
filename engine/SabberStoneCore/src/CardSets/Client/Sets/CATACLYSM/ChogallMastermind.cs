using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class ChogallMastermind
    {
        [LeagueCard("CATA_726", 125432, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            ColossalRules.Declare(card, "CATA_726t", "CATA_726t1");
        }
        [LeagueCard("CATA_726t", 125433, StandardModule = true)]
        internal static void ConfigureArm(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g,c,s,t,stack) => HeraldRules.ConsumeNeighbor((Minion)s))
            } };
        }
        [LeagueCard("CATA_726t1", 125435, StandardModule = true)]
        internal static void ConfigureOtherArm(Card card) => ConfigureArm(card);
        [LeagueCard("CATA_726te", 127988, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } };
        }
    }
}
