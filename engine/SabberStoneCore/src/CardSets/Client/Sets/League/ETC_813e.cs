using SabberStoneCore.Model.Entities;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ElectricSlide
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a4c9392002ce）。
        [LeagueCard("ETC_813e", 90791, Version = "e16a6d680fbd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            var aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsSpell };
            aura.RemoveTrigger = (TriggerType.CAST_SPELL, null);
            card.Power = new Power { Aura = aura };
        }
    }
}
