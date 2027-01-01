using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SpiritOfTheBadlands
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ea0bfd8bc0fc）。
        [LeagueCard("WW_337", 100124, Version = "ea0bfd8bc0fc")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(
                new ConditionTask(EntityType.SOURCE, new SelfCondition(StartedWithNoDuplicates)),
                new FlagTask(true, new AddCardTo(MirageId, EntityType.HAND))) };
        }
    }
}
