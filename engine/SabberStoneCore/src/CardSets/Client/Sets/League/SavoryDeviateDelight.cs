using System.Linq;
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
    /// 美味变异鱼（WC_017）：「将双方玩家手牌中的一张随从牌变形成为海盗或潜行随从牌。」
    /// 每个玩家手里随机一张随从（没有随从的那一边不动），各自从「海盗随从或潜行随从」池里随机取一张，
    /// 走引擎的变形块（Generic.ChangeEntityBlock，和 ChangeEntityTask 同一条路）。池是两个过滤器的并集，按本卡登记（OfflinePool）。
    /// </summary>
    internal static class SavoryDeviateDelight
    {
        internal const int DbfId = 63359;

        internal static OfflinePoolFilter Pool() => OfflinePoolFilter.Union(
            OfflinePoolFilter.Random(type: CardType.MINION, race: Race.PIRATE),
            OfflinePoolFilter.Random(type: CardType.MINION, keyword: GameTag.STEALTH));

        [OfflinePool("WC_017", 63359)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("pirate-or-stealth-minion", Pool(), new[] { "ROGUE" }, destination: PoolDestination.Transform)
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8f6eb502ceaf）。
        [LeagueCard("WC_017", 63359, Version = "8f6eb502ceaf")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                foreach (var owner in new[] { controller, controller.Opponent })
                {
                    var minions = owner.HandZone.Where(p => p.Card.Type == CardType.MINION).ToArray();
                    if (minions.Length == 0) continue;
                    Card pick = context.PickRandomCard(Pool(), recipeDbfId: DbfId);
                    if (pick != null)
                        Generic.ChangeEntityBlock.Invoke(owner, minions[game.Random.Next(minions.Length)], pick, true);
                }
            }) };
        }
    }
}
