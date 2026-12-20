using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 血肉巨人（SCH_140）：「你的英雄的生命值每在你的回合中变化一次，本牌的法力值消耗便减少（1）点。」
    /// 费用走引擎的动态费用光环（AdaptiveCostEffect，上游巨人的同一个写法）：费用每一步都按
    /// 「对局事实」里英雄生命变化的次数现算（HistoryFacts 记每一次英雄生命变化，带发生时的行动方），
    /// 只数「自己的英雄、自己的回合」的那些；在手里才生效（抽到手时费用就是对的）。
    /// </summary>
    internal static class FleshGiant
    {
        internal const int DbfId = 59585;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 121d43dda2a5）。
        [LeagueCard("SCH_140", 59585, Version = "121d43dda2a5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ConsumesHistory = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(Discount) };
        }

        // 自己的英雄在自己的回合里生命变化的次数（伤害、治疗、付血都算变化）。
        private static int Discount(IPlayable playable)
        {
            var controller = playable.Controller;
            return playable.Game.HistoryFacts.Query.HealthChanges()
                .Count(fact => fact.ControllerId == controller.Id && fact.ActiveControllerId == controller.Id);
        }
    }
}
