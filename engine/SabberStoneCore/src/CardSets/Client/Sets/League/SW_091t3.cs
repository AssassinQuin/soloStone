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

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6a797abce514）。
        [LeagueCard("SW_091t3", 65160, Version = "bb3842dff1b2")]
        internal static void ConfigureStepThree(Card card) =>
            QuestStep(card, TamsinDbfId, "SW_091t4", QuestRewardKind.CardToHand);
    }
}
