using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class GlowstoneGyreworm
    {

        // 锻造后的亮石旋岩虫（DEEP_024t，dbf 102425）：卡表文本「Forged, Lifesteal Battlecry: Deal 5 damage.」
        [LeagueCard("DEEP_024t", ForgedDbfId, Version = "4a6f529e2a9c")]
        internal static void ConfigureForged(Card card)
        {
            card.Implemented = true;
            card.SetPrintedLifesteal(true);
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new DamageTask(5, EntityType.TARGET) };
        }
    }
}
