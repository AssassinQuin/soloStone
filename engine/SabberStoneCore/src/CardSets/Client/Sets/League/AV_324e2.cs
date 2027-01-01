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

        /// <summary>被选中那张的加生命附魔：脚本数值 1 是偷到的总量。</summary>
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 018aa0b98f57）。
        [LeagueCard("AV_324e2", 76050, Version = "018aa0b98f57")]
        internal static void ConfigureSuperior(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = SabberStoneCore.Enchants.Enchants.AddHealthScriptTag };
        }
    }
}
