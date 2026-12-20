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
    /// 玛法里奥的礼物（GIFT_10）：「发现一张临时的野性之怒，野性成长或横扫。」
    /// 三个固定的选项（OG_047、CS2_013、CS2_012），选中哪张就把那张的复制放进手牌并标成临时牌
    /// （TemporaryRules.Make：回合结束时弃掉，写法同 Bloodpetal Biome）。选的是发现，记进对局事实；
    /// 手牌满时放不进去，照样烧掉。挂着的选择是引擎的待回答决定（Game.GetPendingDecisions / TryAnswer），
    /// 被别的效果间接施放时由引擎自己随机选完（DecisionSpellTask 的自动路径）。
    /// </summary>
    internal static class MalfurionsGift
    {
        internal const int DbfId = 103663;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 1589539c7ddb）。
        [LeagueCard("GIFT_10", 103663, Version = "1589539c7ddb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new DecisionSpellTask("league/gift-10-malfurions-gift/v1",
                // 卡面说「发现」：按发现记挪到 DiscoverThenContinueTask 的准备步骤里（league-discover-event 的
                // 扫描靠 OfferPreparations 表核对，图里看不见 Offers 自己做的标记）。
                new DiscoverThenContinueTask(Offers, DiscoverRealRules.PrepareDiscover), TakeChosen) };
        }

        // 固定的三个选项，按文本的顺序；按发现记在准备步骤里做。
        private static Card[] Offers(Game game, Controller controller, IEntity source, TaskStack stack)
        {
            using var scope = game.Facts.ChoiceOffers();
            Generic.CreateChoiceCards(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK,
                new[] { Cards.FromId("OG_047"), Cards.FromId("CS2_013"), Cards.FromId("CS2_012") }, null);
            return System.Array.Empty<Card>();
        }

        // 选中的那张从搁置区进手牌，并标成临时牌。
        private static readonly ISimpleTask TakeChosen = new CustomTask((g, c, s, t, k) => {
            var chosen = k.Playables.LastOrDefault();
            if (chosen == null || chosen.Zone != c.SetasideZone) return;
            Generic.RemoveFromZone(c, chosen);
            TemporaryRules.Make(chosen);
            Generic.AddHandPhase(c, chosen);
        });
    }
}
