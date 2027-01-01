using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EonarTheLifeBinder
    {

        // 繁茂似锦（TTN_903t3，dbf 96709）：「使你的法力结晶恢复。」回满这个回合用掉的（RefreshMana 只降
        // RESOURCES_USED；过载锁着的、临时上限照旧，同引擎里每一个 Refresh 的惯例）。
        [LeagueCard("TTN_903t3", 96709, Version = "da7c99c00d2f")]
        internal static void ConfigureFlourish(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new EffectContext(g, c.Id, s.Id).RefreshMana(c.UsedMana);
            }) };
        }
    }
}
