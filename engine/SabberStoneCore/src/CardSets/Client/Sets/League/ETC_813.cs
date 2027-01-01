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
    internal static partial class JazzBass
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 2c28d8cb7c8f）。
        [LeagueCard("ETC_813", 90781, Version = "2c28d8cb7c8f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                // FastExecution：事件号（这次过载的结晶数）只在事件现场读得到（上游咒法石同款）。
                Trigger = new Trigger(TriggerType.OVERLOAD) {
                    FastExecution = true,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, stack) =>
                    {
                        int amount = g.CurrentEventData?.EventNumber ?? 0;
                        s[OverloadedWhileEquipped] = s[OverloadedWhileEquipped] + amount;
                    })
                },
                DeathrattleTask = new CustomTask((g, c, s, t, stack) =>
                {
                    int amount = 1 + s[OverloadedWhileEquipped];
                    for (int i = 0; i < amount; i++)
                        Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c.Hero);
                })
            };
        }
    }
}
