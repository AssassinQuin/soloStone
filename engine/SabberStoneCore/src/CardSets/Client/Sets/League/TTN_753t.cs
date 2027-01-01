using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BellowingFlames
    {

        // 锻造后的鼓动火焰（TTN_753t，dbf 98566）：「Forged. Deal $5 damage to a minion, then deal
        // $5 damage split among all enemy minions.」目标同卡面，两段各自吃当时的法术伤害。
        [LeagueCard("TTN_753t", ForgedDbfId, Version = "d3a015cd11d4")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new DamageTask(5, EntityType.TARGET),
                Blast) };
        }
    }
}
