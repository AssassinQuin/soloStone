using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    internal static partial class BarrelOfSludge
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 804560cc32a1）。
        [LeagueCard("WW_044t", 100963, Version = "804560cc32a1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = Burst,
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.DISCARD) {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = Burst
                    },
                    new Trigger(TriggerType.CARD_DESTROYED) {
                        TriggerActivation = TriggerActivation.HAND_OR_DECK,
                        TriggerSource = TriggerSource.SELF,
                        SingleTask = Burst
                    }) };
        }
    }
}
