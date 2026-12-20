using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灵魂指引（YOP_024，dbf 61962）：1 费法术（暗月竞速赛迷你系列，德鲁伊/萨满双职业）。
    /// 卡表文本「检视两张法术牌。将其中一张置入你的手牌；或者<b>过载：</b>（1），获取这两张牌。」
    /// 规则出处（Hearthstone Wiki 的 Guidance 页，2026-12-20 下载原页读过）：备注「Guidance uses an interface
    /// similar to Discover, but the third choice is replaced with Spirit Path.」「Despite its functional similarity,
    /// Guidance is neither a Discover nor a Choose One card, and will not benefit from synergies affecting either
    /// ability.」；改动记录 20.4.0.84593（2021-06-03）「Fixed a bug where Guidance's Spirit Path option was not
    /// being counted as an Overload card when selected.」——过载只在选了「获取两张」的那一下发生。
    /// 三选项的选择用 LeagueChoices 的现有实体选择（Griftah 同一条路）：两张随机法术牌 + 衍生牌灵力之路。
    /// 第三个选项是衍生牌灵力之路（YOP_024t，dbf 63148「Add both spells to your hand. Overload (1)」，行在
    /// 联赛 facts 里）：建实体挂到挂起区当选项，选它 = 选「过载：（1）获取这两张」（效果由本卡的回答
    /// 回调执行，两张候选的实体号记在打出的这张灵魂指引身上；YOP_024t 本身不发不进池，行为空）。
    /// 过载：卡表行带 OVERLOAD(215)=1，引擎的施法路径会照标签在结算后自动过载——原版只有选「获取两张」才
    /// 过载（上面的 20.4 修复记录），所以 Configure 里把 HasOverload 关掉，过载由回答回调手补
    /// （OverloadOwed/OverloadThisGame 各 +1、发 OnOverloadTrigger、历史里补 POWER 块，照 Generic.OverloadBlock）。
    /// 选择不是发现、不是抉择一（页面备注），所以不声明 DiscoverPick，不挂 AFTER_DISCOVER。
    /// 两张法术从「本方职业 + 中立」的狂野法术池里各取各的（第二张排除第一张的卡号）；PoolRequirement 照
    /// 引擎规矩声明（PickRandomCard 要声明的池）。检视的两张挂在挂起区，选中的摘出来进手牌
    /// （Generic.RemoveFromZone + Generic.AddHandPhase，出挂起区先摘），没选的留在挂起区作废，手牌满时
    /// 进不去的没了（Griftah 同口径）。
    /// </summary>
    internal static class Guidance
    {
        internal const int DbfId = 61962;
        internal const string PathId = "YOP_024t";
        /// <summary>私有标签：记在打出的这张灵魂指引实体上的两个候选实体号。</summary>
        private const GameTag OfferOne = (GameTag)32327;
        private const GameTag OfferTwo = (GameTag)32328;

        private static readonly OfflinePoolFilter SpellPool =
            new OfflinePoolFilter(classMode: PoolClassMode.ControllerAndNeutral, type: CardType.SPELL);

        [LeagueCard("YOP_024", DbfId, Version = "eaef835b7b46")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 出牌路径的自动过载关掉（见上）；过载在选中「获取两张」时手补。
            card.HasOverload = false;
            LeagueChoices.AnswerBySpell(card, Resolve);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 衍生牌灵力之路（YOP_024t，dbf 63148）：「Add both spells to your hand. Overload (1)」。
        // 它是选项实体：选中的效果（两张进手 + 过载（1））由灵魂指引的 Resolve 执行（两张候选记在
        // 灵魂指引身上，YOP_024t 自己看不到）。本身不进任何池、不可收集，行为空。
        [LeagueCard(PathId, 63148, Version = "3c501e519fad")]
        internal static void ConfigurePath(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        [OfflinePool("YOP_024", DbfId)]
        internal static PoolRequirement[] DeclareSpellPool() => new[] {
            new PoolRequirement("class-spell", SpellPool, new[] { "DRUID", "SHAMAN" },
                destination: PoolDestination.Hand)
        };

        // 检视两张法术：池里随机取两张（第二张排除第一张的卡号），建实体挂到挂起区，
        // 候选实体号记在这张灵魂指引身上，连灵力之路一起作为三个选项开选择。
        private static readonly ISimpleTask OpenChoice = new CustomTask((game, controller, source, target, stack) =>
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            Card first = ctx.PickRandomCard(SpellPool, recipeDbfId: DbfId);
            if (first == null) return;                                     // 池里没有法术：什么也不发生
            Card second = ctx.PickRandomCard(SpellPool, card => card.Id == first.Id, recipeDbfId: DbfId);
            var spell = (IPlayable)source;
            var offers = new List<IPlayable>();
            var one = Entity.FromCard(controller, first, new EntityData(), controller.SetasideZone);
            spell[OfferOne] = one.Id;
            offers.Add(one);
            if (second != null)
            {
                var two = Entity.FromCard(controller, second, new EntityData(), controller.SetasideZone);
                spell[OfferTwo] = two.Id;
                offers.Add(two);
            }
            var path = Entity.FromCard(controller, Cards.FromId(PathId), new EntityData(),
                controller.SetasideZone, creator: spell);                  // 第三个选项：灵力之路
            offers.Add(path);
            LeagueChoices.PickExisting(ctx, offers, chosen => { });
        });

        // 回答：选中灵力之路 = 过载（1）并把两张都进手牌；选中一张法术 = 只有它进手牌。
        private static void Resolve(IPlayable source, IPlayable chosen)
        {
            var game = source.Game;
            var controller = source.Controller;
            if (chosen.Card.Id != PathId)
            {
                if (controller.HandZone.IsFull) return;
                Generic.RemoveFromZone(controller, chosen);
                Generic.AddHandPhase(controller, chosen);
                return;
            }
            // 手补过载（1），照 Generic.OverloadBlock 的口径（被反制不到这里：选择挂在结算里）。
            if (game.History) game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.BlockStart(
                BlockType.POWER, source.Id, "", 1, 0));
            controller.OverloadOwed += 1;
            controller.OverloadThisGame += 1;
            game.TriggerManager.OnOverloadTrigger(source, 1);
            if (game.History) game.PowerHistory.Add(SabberStoneCore.Kettle.PowerHistoryBuilder.BlockEnd());

            foreach (int offerId in new[] { source[OfferOne], source[OfferTwo] })
            {
                if (offerId <= 0 || !game.IdEntityDic.TryGetValue(offerId, out var offer)) continue;
                if (controller.HandZone.IsFull) break;
                Generic.RemoveFromZone(controller, offer);
                Generic.AddHandPhase(controller, offer);
            }
        }
    }
}
