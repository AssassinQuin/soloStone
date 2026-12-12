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
    /// <summary>
    /// 暗影之门（REV_938，dbf 77556）：1 费法术。「抽一张法术牌。注能（2）：将它的一张临时复制置入你的手牌。」
    /// 注能走引擎的手牌进度（Actions/HandProgressRules 的 FriendlyDeaths）：在手里时友方随从每死去一个前进一格，
    /// 数到 0 换成卡表里「已注能」的那张 REV_938t，保留手里的附魔，之后不会变回去；没注满就离开手牌，回来时从头数。
    /// 抽法术牌用引擎的按条件抽牌（EffectContext.DrawWhere），没有法术牌就不抽、不吃疲劳。
    /// </summary>
    internal static class DoorOfShadows
    {
        private const string Infused = "REV_938t";

        [LeagueCard("REV_938", 77556, Version = "ef758b7bf916")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
            card.HandProgress = new HandProgressDefinition(Infused, 2, HandProgressMode.FriendlyDeaths);
            card.Power = new Power { PowerTask = EffectContext.Task(ctx => {
                ctx.DrawWhere(candidate => candidate.Card.Type == CardType.SPELL);
                return TaskState.COMPLETE;
            }) };
        }

        // 已注能的暗影之门（REV_938t）：抽一张法术牌，再把它的一张临时复制放进手牌。
        [LeagueCard("REV_938t", 80814, Version = "4e98e3289af2")]
        internal static void ConfigureInfused(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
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
