using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 一件不留（TOY_519）：「随机召唤两个法力值消耗为（4）的随从。在本回合中你每抽过一张牌，本牌的法力值消耗便减少（1）点。」
    /// 两个随从各从「4 费随从」池里随机取一张（引擎的离线池，整副狂野池），各召唤一次；池按本卡登记（OfflinePool）。
    /// 减费是 AdaptiveCostEffect，读本家「本回合抽过的牌数」（NumCardsDrawnThisTurn），打出去时算在抽牌之前，自己不打折。
    /// </summary>
    internal static class EverythingMustGo
    {
        internal const int DbfId = 104864;

        [OfflinePool("TOY_519", 104864)]
        internal static PoolRequirement[] DeclarePools() => new[] {
            new PoolRequirement("4-cost-minion", OfflinePoolDeclarations.FourCostMinion(), new[] { "ROGUE" },
                destination: PoolDestination.Summon)
        };

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 133bb974326f）。
        [LeagueCard("TOY_519", 104864, Version = "133bb974326f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsDrawnThisTurn),
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    for (int i = 0; i < 2; i++)
                    {
                        Card pick = context.PickRandomCard(OfflinePoolDeclarations.FourCostMinion(), recipeDbfId: DbfId);
                        if (pick != null) context.Summon(pick.Id);
                    }
                })
            };
        }
    }
}
