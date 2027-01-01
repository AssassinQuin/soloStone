using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class SoulImmolation
    {
        [LeagueCard("JAIL_EVENT_101", 130086, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.PoweredUpWhen(UpgradedCondition);
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                if (UpgradedCondition((IPlayable)s)) {
                    var power = c.Hero.HeroPower;
                    power[Upgrades]++;
                    power[(GameTag)2] = 2 + power[Upgrades];
                } else {
                    new ReplaceHeroPower(Cards.FromId("JAIL_EVENT_101hp")).Process(g,c,s,null);
                    c.Hero.HeroPower[(GameTag)2] = 2;
                    BasicHeroPowerRules.EnrollPowerAuras(c, c.Hero.HeroPower);
                }
            }) };
        }
    }
}
