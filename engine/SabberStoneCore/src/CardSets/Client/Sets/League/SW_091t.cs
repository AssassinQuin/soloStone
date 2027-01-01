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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 92a89bc93d52）。
        [LeagueCard("SW_091t", 64901, Version = "75f7e9ee8ab4")]
        internal static void ConfigureStepTwo(Card card) =>
            QuestStep(card, StepThreeDbfId, "SW_091t3", QuestRewardKind.NextStepIntoPlay);
    }
}
