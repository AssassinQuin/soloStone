using SabberStoneCore.Enchants;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 三角测量（GDB_451）：「从你的牌库中发现一张不同的法术牌，并将它的 3 张复制洗入你的牌库。」
    /// 发现走 LeagueChoices 的「在现有实体里选一张」：选项是牌库里互不相同的法术原实体，最多三个
    /// （照 LeagueDiscover 的取样写法，不足给现有的张数，牌库里没有法术就不开选择）；
    /// 回答后把选中的那张的 3 张崭新复制洗进牌库，原实体留在牌库里不动。
    /// </summary>
    internal static class Triangulate
    {
        internal const int DbfId = 110968;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 15ad00b2a603）。
        [LeagueCard("GDB_451", 110968, Version = "15ad00b2a603")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「发现」：现有实体选择按发现记（LeagueChoices.DiscoverPick），答完发
            // 「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 牌库里互不相同的法术原实体，均匀取最多三个（同名的两张算一个选项）。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
        {
            List<List<IPlayable>> groups = c.DeckZone.Where(p => p.Card.Type == CardType.SPELL)
                .GroupBy(p => p.Card.Identity).Select(group => group.ToList()).ToList();
            List<IPlayable> offers = DiscoverRealRules.Take(groups, 3, c.Game)
                .Select(group => group.Count == 1 ? group[0] : group[c.Game.Random.Next(group.Count)])
                .ToList();
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k), offers, Resolve);
        });

        // 选中的法术原实体不动；它的 3 张复制洗进牌库（牌库满就少洗，不烧牌）。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            for (int i = 0; i < 3 && !controller.DeckZone.IsFull; i++)
            {
                var copy = Entity.FromCard(controller, chosen.Card);
                Generic.ShuffleIntoDeck(controller, chosen, copy);
            }
        }
    }
}
