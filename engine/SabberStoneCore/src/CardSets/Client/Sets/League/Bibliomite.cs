using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 案卷书虫（REV_511，dbf 78150）：2 费 2/2。「战吼：选择一张你的手牌洗入你的牌库。」
    /// 挂起选择（LeagueChoices，选项是手里的每张原实体，不足就没得选、手里没牌什么都不发生），
    /// 回答后把选中的那张洗回牌库。
    /// </summary>
    internal static class Bibliomite
    {
        internal const int DbfId = 78150;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3562805829de）。
        [LeagueCard("REV_511", 78150, Version = "3562805829de")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            LeagueChoices.AnswerBy(card, Resolve);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 选项是手里的全部原实体；手里没牌就不开选择。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) => {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            LeagueChoices.PickExisting(ctx, c.HandZone.ToArray(), Resolve);
        });

        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            Generic.RemoveFromZone(controller, chosen);
            Generic.ShuffleIntoDeck(controller, chosen, chosen);
        }
    }
}
