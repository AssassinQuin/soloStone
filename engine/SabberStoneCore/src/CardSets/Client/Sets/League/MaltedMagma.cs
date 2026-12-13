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
    /// 打完把下一杯的版本洗进牌库：3 杯 → 2 杯麦芽岩浆（VAC_323t）→ 最后一杯麦芽岩浆（VAC_323t2），
    /// 最后一杯打完不再洗（来源：hearthstone.wiki.gg 的 Malted Magma 词条，升级链就是逐杯洗回）。
    /// 三张共用同一个配方，只差「下一杯」的卡牌 ID。
    /// </summary>
    internal static class MaltedMagma
    {
        internal const int DbfId = 106532;      // VAC_323（3 杯）
        internal const int NextDbfId = 108858;  // VAC_323t（2 杯）
        internal const int LastDbfId = 108859;  // VAC_323t2（最后一杯）

        internal static void Configure(Card card) => Configure(card, "VAC_323t");
        internal static void ConfigureNext(Card card) => Configure(card, "VAC_323t2");
        internal static void ConfigureLast(Card card) => Configure(card, null);

        private static void Configure(Card card, string nextId)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, stack) =>
                {
                    new DamageTask(1, EntityType.ENEMIES, true).Process(g, c, s, t, stack);
                    if (nextId == null || c.DeckZone.IsFull) return;
                    var next = Entity.FromCard(c, Cards.FromId(nextId));
                    Generic.ShuffleIntoDeck(c, s, next);
                })
            };
        }
    }
}
