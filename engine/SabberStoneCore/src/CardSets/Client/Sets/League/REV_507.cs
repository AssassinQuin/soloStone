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
    internal static partial class DisposeOfEvidence
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4a7b0fa3a181）。
        [LeagueCard("REV_507", 78117, Version = "ff18fc516d03")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            LeagueChoices.AnswerBy(card, Resolve);
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new AddEnchantmentTask(EnchantId, EntityType.HERO), OpenChoice, LeagueChoices.Deliver) };
        }
    }
}
