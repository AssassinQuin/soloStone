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

        // 递归模块（TOY_330t92）：1 费 1/1。「亡语：将本牌洗入你的牌库。」洗进去的是本随从现在这张牌：亡语由合成后的
        // 随从执行，来源是它，所以带模块的版本回到牌库；洗的是新的一张（卡面的数值，不带身上的附魔和伤）。
        [LeagueCard("TOY_330t92", 104944, Version = "143130338074")]
        internal static void ConfigureRecursive(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((g, c, s, t, k) => Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, s.Card)))
            };
        }
    }
}
