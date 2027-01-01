using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Metamorphosis
    {

        [LeagueCard("TOY_400t6p2", BlastLastDbfId, Version = "6586d2f96113")]
        internal static void ConfigureBlastLast(Card card)
        {
            card.Implemented = true;
            card.Tags[UsesLeft] = 1;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_ENEMY_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask(Blast) };
        }

    }
}
