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

        // 计数模块（TOY_330t98）：4 费 1/3。「你每有一个随从，本牌的法力值消耗便减少（1）点。」走引擎的动态费用光环
        // （同血肉巨人），只数自己场上能被效果看到的随从。
        [LeagueCard("TOY_330t98", 104950, Version = "153a5b668b2e")]
        internal static void ConfigureTicking(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.CountInteractable()) };
        }
    }
}
