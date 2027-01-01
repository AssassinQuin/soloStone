using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LifebindersGift
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2a77d28f3f92）。
        [LeagueCard("TTN_955B", 100095, Version = "2a77d28f3f92")]
        internal static void ConfigureGrowth(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsSpell),
                    new AddEnchantmentTask("TTN_955Be", EntityType.STACK))
            };
        }
    }
}
