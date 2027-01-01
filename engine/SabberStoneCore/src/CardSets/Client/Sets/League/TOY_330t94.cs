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

        // 能量模块（TOY_330t94）：2 费 1/3。「在你的回合开始时，使本随从的攻击力翻倍。」
        [LeagueCard("TOY_330t94", 104946, Version = "1a3824fb4064")]
        internal static void ConfigurePower(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                SingleTask = new CustomTask((g, c, s, t, k) =>
                    new EffectContext(g, c.Id, s.Id).GiveBuff(s.Id, DoubledAttack))
            } };
        }
    }
}
