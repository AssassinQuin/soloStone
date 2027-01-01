using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DoorOfShadows
    {

        // 已注能的暗影之门（REV_938t）：抽一张法术牌，再把它的一张临时复制放进手牌。
        [LeagueCard("REV_938t", 80814, Version = "4e98e3289af2")]
        internal static void ConfigureInfused(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var drawn = new EffectContext(g, c.Id, s.Id, t?.Id, stack).DrawWhere(candidate => candidate.Card.Type == CardType.SPELL);
                // 没抽到，或者手牌满了抽到的那张被烧掉：没有「它」，不加复制。
                if (drawn == null || drawn.Zone != c.HandZone) return;
                // 先标临时再进手牌：手牌满了复制在被烧掉的途中，事后就不能再标（见 docs/PITFALLS.md）。
                Generic.Copy(c, s, drawn, Zone.HAND, initialize: copy => TemporaryRules.Make(copy));
            }) };
        }
    }
}
