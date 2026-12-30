// 麦芽岩浆（VAC_323/t/t2）单卡行为文件：三杯饮料，打完下一杯进手牌。
// 挂钩点：LeagueCardAttribute 自动登记；伤害段与补杯段都在本文件的共享配方里。
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 麦芽岩浆（VAC_323，t / t2 是后两杯）：「对所有敌人造成 $1 点伤害。（还剩 3 杯！）」
    /// 打完把下一杯的版本放进手牌：3 杯 → 2 杯麦芽岩浆（VAC_323t）→ 最后一杯（VAC_323t2）→ 到头。
    /// 读法：补杯进手牌（重演实测：真局里后一杯同回合从手牌接续打出、牌库数没动），
    /// 手牌满那一杯进墓地（AddCardTo 的既有处理）。
    /// 三张共用同一个配方，只差「下一杯」的卡牌 ID。
    /// </summary>
    internal static class MaltedMagma
    {
        internal const int DbfId = 106532;      // VAC_323（3 杯）
  // VAC_323t（2 杯）
        internal const int LastDbfId = 108859;  // VAC_323t2（最后一杯）

        [LeagueCard("VAC_323", 106532, Version = "43a052f3ac8a")]
        internal static void Configure(Card card) => Configure(card, "VAC_323t");
        [LeagueCard("VAC_323t", 108858, Version = "1035283d5638")]
        internal static void ConfigureNext(Card card) => Configure(card, "VAC_323t2");
        [LeagueCard("VAC_323t2", 108859, Version = "1498f76a5c7c")]
        internal static void ConfigureLast(Card card) => Configure(card, null);

        private static void Configure(Card card, string nextId)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    new DamageTask(1, EntityType.ENEMIES, true).Process(g, c, s, t, stack);
                    if (nextId != null) new AddCardTo(nextId, EntityType.HAND).Process(g, c, s, t, stack);
                })
            };
        }
    }
}
