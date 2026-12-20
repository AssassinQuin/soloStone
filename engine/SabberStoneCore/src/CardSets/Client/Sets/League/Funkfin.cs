using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 放克鱼人（ETC_337）：「圣盾。你的圣盾随从拥有+2攻击力。」圣盾来自卡表。
    /// 光环覆盖本方战场（AuraType.BOARD，自己也在内），只给此刻带着圣盾的随从；Restless 让它每次结算都重看一遍，
    /// 圣盾破了 +2 就跟着掉、别的随从获得圣盾就跟着加上。沉默、离场时光环一起没了。
    /// </summary>
    internal static class Funkfin
    {
        internal const int DbfId = 91066;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 02789089be37）。
        [LeagueCard("ETC_337", 91066, Version = "02789089be37")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2)) {
                    Condition = new SelfCondition(m => m is Minion minion && minion.HasDivineShield),
                    Restless = true
                }
            };
        }
    }
}
