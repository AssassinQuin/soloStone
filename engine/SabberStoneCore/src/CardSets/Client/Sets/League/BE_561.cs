using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ForgeOfOrigination
    {
        [LeagueCard("BE_561", DbfId, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { LocationActivation = new LocationActivation {
                Target = LocationTargetKind.None, RequiresFreeSlot = true,
                Task = new CustomTask((g, c, s, t, stack) => {
                    var ctx = new EffectContext(g, c.Id, s.Id);
                    int golem = ctx.SummonAtLocation("BE_561t");
                    if (golem != 0 && c.Hero.Armor >= 3)
                    {
                        c.Hero.Armor -= 3;
                        ctx.GiveBuff(golem, "BE_561e");
                    }
                    s[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                })
            } };
        }
    }
}
