using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 卡牌评级师（TOY_054，dbf 102472）：3 费 2/2。
    /// 「战吼：如果你在本牌在你手中时施放过法术，从你的牌库中发现一张牌。」
    /// 手牌区激活的施法触发往自己身上记一笔（私有标签）；战吼时有这笔，就从自己的牌库里
    /// 随机给三张原有的牌（原实体开选择，照液压压裂的写法），选中的那张复制进手牌——
    /// 发现语义是加一张复制，牌库不动。牌库不足三张给现有的张数，牌库空就没有选择。
    /// </summary>
    internal static class CardGrader
    {
        internal const int DbfId = 102472;

        /// <summary>记在自己身上的「手里施放过法术」：卡牌私有的标签。</summary>
        private const GameTag CastedWhileHeld = (GameTag)32611;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 06885939d7f5）。
        [LeagueCard("TOY_054", 102472, Version = "06885939d7f5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 卡面说「Discover a card from your deck」：现有实体选择按发现记（LeagueChoices.DiscoverPick），
            // 答完发「在你发现一张牌后」（league-discover-event 的扫描核对）。
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((g, c, s, t, k) => s[CastedWhileHeld] = 1)
                },
                PowerTask = new CustomTask(OpenDiscover)
            };
        }

        private static void OpenDiscover(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (source[CastedWhileHeld] == 0) return;
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            IPlayable[] offers = ctx.SampleDistinct(controller.DeckZone.ToArray(), 3);
            int heldId = source.Id;   // 闭包只带实体号：快照/重试换了图，回答时在选中实体自己的图里解析
            LeagueChoices.PickExisting(ctx, offers, chosen =>
                Generic.Copy(chosen.Controller, chosen.Controller.Game.IdEntityDic[heldId], chosen, Zone.HAND));
        }
    }
}
