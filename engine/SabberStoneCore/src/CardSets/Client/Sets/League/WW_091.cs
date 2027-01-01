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
    internal static partial class PopgarThePutrid
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e684bdd448f5）。
        [LeagueCard("WW_091", 102144, Version = "9c3e1d5a5b3b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = FelSpell },
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = FelSpell,
                    SingleTask = new CustomTask((g, c, s, t, k) => {
                        if (t != null && t.Card[GameTag.SPELL_SCHOOL] == 7) t[GameTag.LIFESTEAL] = 1;
                    }) },
                PowerTask = new AddCardTo("WW_044t", EntityType.HAND, 2) };
        }
    }
}
