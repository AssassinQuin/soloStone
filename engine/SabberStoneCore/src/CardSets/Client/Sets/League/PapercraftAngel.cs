using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 纸艺天使（TOY_381）：「你的英雄技能的法力值消耗为（0）点。」英雄技能费用的光环（和上游「英雄技能费用为 (1)」
    /// 的随从同一个写法），随从进战场时光环生效，换英雄技能时引擎自己把光环跟过去，沉默或离场时撤掉。
    /// </summary>
    internal static class PapercraftAngel
    {
        internal const int DbfId = 103492;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d9e3e376fc97）。
        [LeagueCard("TOY_381", 103492, Version = "d9e3e376fc97")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)) };
        }
    }
}
