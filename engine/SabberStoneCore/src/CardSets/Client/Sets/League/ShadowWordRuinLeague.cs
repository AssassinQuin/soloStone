using SabberStoneCore.Enchants;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Conditions;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 暗言术：毁（EX1_197，怀旧版）：「消灭所有攻击力大于或等于 5 的随从。」
    /// 核心系列的那张（CORE_EX1_197）上游已带行为，怀旧版的编号没有登记；行为照抄 CORE 的写法。
    /// </summary>
    internal static class ShadowWordRuinLeague
    {
        internal const int DbfId = 60070;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 f637cfc9d4aa）。
        [LeagueCard("EX1_197", 60070, Version = "f637cfc9d4aa")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = ComplexTask.Create(new IncludeTask(EntityType.ALLMINIONS),
                new FilterStackTask(new SelfCondition(p => ((Minion)p).AttackDamage >= 5)), new DestroyTask(EntityType.STACK)) };
        }
    }
}
