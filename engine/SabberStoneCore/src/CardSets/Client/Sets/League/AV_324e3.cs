using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ShadowWordDevour
    {

        /// <summary>其他随从的减生命附魔：固定减 1。</summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 74160f1d869f）。
        [LeagueCard("AV_324e3", 76057, Version = "9d4b1c0bb946")]
        internal static void ConfigureInferior(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(-1)) };
        }
    }
}
