using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class ZilliaxDeluxe3000
    {

        // 失控模块（TOY_330t93）：2 费 4/4。「在你的回合结束时，对你的英雄造成 3 点伤害。」回合结束触发不带 EitherTurn，
        // 只在它主人的回合结束时点亮（同达克汗·德拉希尔）。
        [LeagueCard("TOY_330t93", 104945, Version = "1664f1cc3f31")]
        internal static void ConfigureHaywire(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g, c, s, t, k) => new EffectContext(g, c.Id, s.Id).Damage(c.Hero.Id, 3))
            } };
        }
    }
}
