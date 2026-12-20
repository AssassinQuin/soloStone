using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 末日仪式（Story_09_RitualofDoom）：「消灭一个友方随从。如果你有 5 个或更多随从，召唤一个 5/5 恶魔。」
    /// 「有 5 个或更多」数的是结算时的场面，被消灭的那个也算在内，所以先记数、再消灭。恶魔是衍生 CS3_002t。
    /// </summary>
    internal static class RitualOfDoom
    {
        internal const int DbfId = 75921;
        internal const int DemonDbfId = 63157;
        internal const string DemonId = "CS3_002t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cd3f9cc54794）。
        [LeagueCard("Story_09_RitualofDoom", 75921, Version = "cd3f9cc54794")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }
            });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) => stack.Number = c.BoardZone.MinionCount),
                    new DestroyTask(EntityType.TARGET),
                    new CustomTask((g, c, s, t, stack) => {
                        if (stack.Number >= 5)
                            new SummonTask(SummonSide.DEFAULT, Cards.FromId(DemonId)).Process(g, c, s, t, stack);
                    }))
            };
        }
    }
}
