using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Gorgonzormu
    {

        // VAC_955t：美味奶酪。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 47ed09f56968）。
        [LeagueCard("VAC_955t", 109395, Version = "47ed09f56968")]
        internal static void ConfigureCheese(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask(SummonThree),
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (s[Level] < 9) s[Level]++;
                    })
                }
            };
        }
    }
}
