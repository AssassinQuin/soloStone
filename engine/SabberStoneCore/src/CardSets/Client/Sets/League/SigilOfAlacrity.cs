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
    /// <summary>
    /// 敏捷咒符（SW_041，dbf 64394）：1 费咒符法术。「在你的下个回合开始时，抽一张牌，
    /// 并使其法力值消耗减少（1）点。」咒符打法同孵蛋咒符：施放时激活一个回合开始触发
    /// （只响一次）；结算时抽一张（EffectContext.DrawEntity），把衍生附魔 SW_041e2
    /// （费用 -1）挂到抽上来的那张上，折扣跟牌走。
    /// </summary>
    internal static class SigilOfAlacrity
    {
        internal const int DbfId = 64394;
        internal const int EnchantDbfId = 71167;
        internal const string EnchantId = "SW_041e2";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 cf7b3f0b704c）。
        [LeagueCard("SW_041", 64394, Version = "cf7b3f0b704c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                new Trigger(TriggerType.TURN_START) {
                    RemoveAfterTriggered = true,
                    SingleTask = DrawAndDiscount
                }.Activate((IPlayable)s, asAncillary: ((IPlayable)s).ActivatedTrigger != null);
            }) };
        }

        // 衍生附魔：费用 -1，挂在抽上来的那张牌上。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 652f63580f4e）。
        [LeagueCard("SW_041e2", 71167, Version = "652f63580f4e")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }

        private static readonly ISimpleTask DrawAndDiscount = new CustomTask((g, c, s, t, k) => {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            var drawn = ctx.DrawEntity();
            if (drawn != null) ctx.GiveBuff(drawn.Id, EnchantId);
        });
    }
}
