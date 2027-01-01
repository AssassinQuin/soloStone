using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TheDemonSeed
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e0ac85e61e01）。
        [LeagueCard("SW_091", 64900, Version = "6162f0fb9488")]
        internal static void Configure(Card card) =>
            QuestStep(card, StepTwoDbfId, "SW_091t", QuestRewardKind.NextStepIntoPlay);
    }
}
