using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 清冷音韵（ETC_369，dbf 92325）：3 费萨满法术。「恢复#8点生命值。压轴：召唤一个3/3并具有嘲讽的元素。」
    /// 压轴（Finale）走 Actions/KeywordRules（付完这张牌的费用以后剩 0 费）：先治疗，再判压轴，成立就召唤 ETC_369t。
    /// 场面满了召唤不出来（EffectContext.Summon 走 SummonTask，自己停）。
    /// </summary>
    internal static class ChillVibes
    {
        [LeagueCard("ETC_369", 92325, Version = "fd312f9f11de")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                if (t != null) ctx.Heal(t.Id, 8);
                if (KeywordRules.Finale(c)) ctx.Summon("ETC_369t");
            }) };
        }

        // 压轴召唤的清冷元素（ETC_369t）：3/3 嘲讽，数值和嘲讽都来自定义。
        [LeagueCard("ETC_369t", 97075, Version = "4ffae6da2170")]
        internal static void ConfigureElemental(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
