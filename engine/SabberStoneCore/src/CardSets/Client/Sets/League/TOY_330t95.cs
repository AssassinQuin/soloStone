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

        // 输能模块（TOY_330t95）：3 费 2/2。「你的其他随从具有+1攻击力。」光环覆盖本方战场、自己除外。
        [LeagueCard("TOY_330t95", 104947, Version = "a4e27a5368e7")]
        internal static void ConfigurePylon(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, Effects.Attack_N(1)) };
        }
    }
}
