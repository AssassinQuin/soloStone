using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 达克汗·德拉希尔（RLK_539，dbf 84302）：吸血（卡表标签）。在你的回合结束时，对敌方英雄造成
    /// 6 点伤害。回合结束触发不带 EitherTurn，引擎只在德拉希尔主人的回合结束时点亮它；触发直接结算，
    /// 死亡照常走之后的死亡处理。
    /// </summary>
    internal static class DarkKhanDrathir
    {
        internal const int DbfId = 84302;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerSource = TriggerSource.ALL,
                FastExecution = true,
                SingleTask = new CustomTask((g, c, s, t, k) =>
                    new EffectContext(g, c.Id, s.Id).Damage(c.Opponent.Hero.Id, 6)) } };
        }
    }
}
