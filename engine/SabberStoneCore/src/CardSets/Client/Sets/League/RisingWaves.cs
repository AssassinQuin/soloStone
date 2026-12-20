using System.Linq;
using SabberStoneCore.Actions;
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
    /// 浪潮涌起（VAC_953，dbf 108337）：3 费法术。「对所有随从造成 $2点伤害。如果没有随从死亡，
    /// 再造成$2点。」第一波 $2（吃法强）打双方随从；然后结算死亡（照引擎的 DeathProcessingAndAuraUpdate），
    /// 对比结算前后的墓地随从数：一只都没多，就再打一波 $2。
    /// </summary>
    internal static class RisingWaves
    {
        internal const int DbfId = 108337;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6dd0ee34755b）。
        [LeagueCard("VAC_953", 108337, Version = "6dd0ee34755b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new CustomTask((g, c, s, t, k) =>
                    k.Number = g.Player1.GraveyardZone.Count + g.Player2.GraveyardZone.Count),
                new DamageTask(2, EntityType.MINIONS, true),
                new DamageTask(2, EntityType.OP_MINIONS, true),
                new CustomTask((g, c, s, t, k) =>
                {
                    g.DeathProcessingAndAuraUpdate();
                    if (g.Player1.GraveyardZone.Count + g.Player2.GraveyardZone.Count != k.Number)
                        return;
                    new DamageTask(2, EntityType.MINIONS, true).Process(g, c, s, t, k);
                    new DamageTask(2, EntityType.OP_MINIONS, true).Process(g, c, s, t, k);
                })) };
        }
    }
}
