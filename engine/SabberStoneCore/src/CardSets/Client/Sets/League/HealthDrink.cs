using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「健康」饮料（VAC_951，dbf 107923）：「吸血。对一个随从造成 $3 点伤害。（还剩3杯！）」
    /// 这瓶饮料共三杯：打出去一次就少一杯，剩下的杯数还握在手里——VAC_951t「还剩2杯」和
    /// VAC_951t2「最后一杯」就是同一瓶剩下的杯数。打出的那杯照常进墓地，进手牌的是新一杯的实体；
    /// 手牌满了放不进去，那一杯就没了。最后一杯打完不再补。三张共用同一段行为：
    /// 吸血走卡表带的 LIFESTEAL 标签（DamageTask 以本牌为来源，结算完自动给英雄回血），
    /// $3 吃法强。
    /// </summary>
    internal static class HealthDrink
    {
        internal const int DbfId = 107923;
        internal const int TwoDrinksDbfId = 111600;
        internal const int LastDrinkDbfId = 111601;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.TARGET, true),
                    new CustomTask(Refill)) };
        }

        // 剩下的杯数：按打出的那张决定下一杯是哪张；最后一杯没有下一杯。
        private static string NextDrink(string id) =>
            id == "VAC_951" ? "VAC_951t" : id == "VAC_951t" ? "VAC_951t2" : null;

        private static void Refill(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            string next = NextDrink(source.Card.Id);
            if (next == null || controller.HandZone.IsFull) return;
            Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(next),
                new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));
        }
    }
}
