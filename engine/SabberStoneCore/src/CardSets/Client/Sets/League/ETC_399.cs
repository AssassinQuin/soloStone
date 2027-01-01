using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class HalveriaDarkraven
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 24250001b21b）。
        [LeagueCard("ETC_399", 96999, Version = "cd48c7c8ce41")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(m => m is Model.Entities.Minion minion && minion.IsRush),
                SingleTask = new CustomTask((g, c, s, t, k) => {
                    var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                    foreach (Minion minion in c.BoardZone.Interactable)
                        ctx.GiveBuff(minion.Id, EnchantId);
                })
            } };
        }
    }
}
