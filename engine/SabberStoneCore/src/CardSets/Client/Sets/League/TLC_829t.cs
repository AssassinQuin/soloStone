using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DissolvingOoze
    {

        [LeagueCard("TLC_829t", 117614, StandardModule = true)]
        internal static void ConfigureBones(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (t is Minion) Generic.AddEnchantmentBlock(g, Cards.FromId("TLC_829te"), (IPlayable)s, t,
                    s[GameTag.TAG_SCRIPT_DATA_NUM_1], s[GameTag.TAG_SCRIPT_DATA_NUM_2]);
            }) };
        }
    }
}
