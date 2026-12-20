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
    /// <summary>
    /// 爵士贝斯（ETC_813）：1 费 0/2 的武器。「亡语：你的下一张法术牌法力值消耗减少（1）点。
    /// （装备期间，过载以提升此效果！）」装备期间每过载 1 个结晶（OVERLOAD 触发，计数记在武器
    /// 自己的私有标签上），亡语的减费就多 1 点。减费按电流滑步（ETC_813e）挂到手牌上：
    /// 手里所有法术便宜 1 点的费用光环、施放第一张法术时移除（Aura 的 RemoveTrigger）——
    /// 挂几层就便宜几点，第一张施放后各层一起移除，效果和「下一张法术便宜 N 点」一致。
    /// </summary>
    internal static class JazzBass
    {
        internal const int DbfId = 90781;
        internal const int EnchantDbfId = 90791;   // ETC_813e「Electric Slide」
        internal const string EnchantId = "ETC_813e";

        /// <summary>装备期间过载过的结晶数（武器自己的私有计数标签）。</summary>
        private const GameTag OverloadedWhileEquipped = (GameTag)32325;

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

    /// <summary>
    /// Electric Slide（ETC_813e）：爵士贝斯的减费附魔——手里法术便宜 1 点，施放法术时移除。
    /// </summary>
    internal static class ElectricSlide
    {
        internal const int DbfId = 90791;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 a4c9392002ce）。
        [LeagueCard("ETC_813e", 90791, Version = "a4c9392002ce")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            var aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsSpell };
            aura.RemoveTrigger = (TriggerType.CAST_SPELL, null);
            card.Power = new Power { Aura = aura };
        }
    }
}
