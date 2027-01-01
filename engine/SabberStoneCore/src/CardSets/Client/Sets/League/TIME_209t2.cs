using System;
using System.Linq;
using System.Collections.Generic;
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
    internal static partial class MuradinHighKing
    {
        [LeagueCard("TIME_209t2",119653, StandardModule = true)]
        internal static void Avatar(Card card)
        {
 card.Implemented=true;
            card.SetPlayRequirements(new Dictionary<PlayReq,int> {{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_FRIENDLY_TARGET,0}});
            card.Power=new Power { PowerTask=new AddEnchantmentTask("TIME_209t2e",EntityType.TARGET) };
        }
    }
}
