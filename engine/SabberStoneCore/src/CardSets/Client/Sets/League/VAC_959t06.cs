using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Griftah
    {

        // 伪劣生灵护符（VAC_959t06）：召唤的那个随从被伪造（VAC_959t06e）钉住，无法攻击。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 56d778f2740e）。
        [LeagueCard("VAC_959t06", 109036, Version = "56d778f2740e")]
        internal static void ConfigureSummonsPhony(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var summoned = SummonFourCost(g, c, s, t, k);
                if (summoned != null)
                    Generic.AddEnchantmentBlock(g, Cards.FromId("VAC_959t06e"), (IPlayable)s, summoned);
            }) };
        }
    }
}
