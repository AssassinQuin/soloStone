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
    internal static partial class BlessingOfTheDragon
    {
        [LeagueCard("EDR_445p", 114023, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                for (int i = 0; i < 2; i++)
                {
                    var portal = Entity.FromCard(c, Cards.FromId("EDR_445pt3"), new EntityData {
                        [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id,
                        [GameTag.TAG_SCRIPT_DATA_NUM_1] = BasicHeroPowerRules.PortalMagnitude(c)
                    });
                    if (!Generic.ShuffleIntoDeck(c, s, portal)) c.GraveyardZone.Add(portal);
                }
            }) };
        }
    }
}
