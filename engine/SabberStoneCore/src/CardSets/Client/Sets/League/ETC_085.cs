using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SymphonyOfSins
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4dae0ccc45d9）。
        [LeagueCard("ETC_085", 91001, Version = "4dae0ccc45d9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask(RecipeKey,
                // 卡面说「发现」：按发现记挪到 DiscoverThenContinueTask 的准备步骤里（league-discover-event 的
                // 扫描靠 OfferPreparations 表核对，图里看不见 Offers 自己做的标记）。
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), PlayChosen) };
        }
    }
}
