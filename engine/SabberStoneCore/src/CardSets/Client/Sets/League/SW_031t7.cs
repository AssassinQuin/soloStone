using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CommandTheElements
    {

        // 风暴召唤者布鲁坎（SW_031t7，dbf 67752）：5 费 7/7。「战吼：在本局对战的剩余时间内，你的法术施放两次。」
        [LeagueCard("SW_031t7", BrukanDbfId, Version = "ee4067ea4dbc")]
        internal static void ConfigureBrukan(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new EffectContext(g, c.Id, s.Id).AddPlayerEffect(StormcallerEnchantId)) };
        }
    }
}
