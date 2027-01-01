using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class LoveEverlasting
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c60fcf858783）。
        [LeagueCard("ETC_335e", 90960, Version = "c60fcf858783")]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new SwitchingAura(AuraType.HAND, SelfCondition.SpellsPlayedThisTurn(0), TriggerType.CAST_SPELL,
                        Effects.ReduceCost(2)) { Condition = SelfCondition.IsSpell },
                Trigger = new Trigger(TriggerType.TURN_END) {
                    Condition = SelfCondition.NotPlayedAnySpellThisTurn,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            };
        }
    }
}
