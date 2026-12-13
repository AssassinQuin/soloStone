using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 追踪术（DS1_184，dbf 1047）的联赛校正版：卡表这一版的文本是「发现一张你牌库中的牌」，自带的那份
    /// 还是旧文本（「看三张、抽一张、弃其余」的上游行为），校正版照 <c>LeagueFacts.Correct</c> 的规矩沿用原卡行为，
    /// 只换文本和数值。这里把行为配到校正版上：还是牌顶三张挪进备选区、选中的一张进手牌，但选择按发现记
    /// （HistoryDiscoverId），答完由引擎的发现收口（DiscoverRealRules.Completed）发「在你发现一张牌后」——
    /// 卡面说「发现」就是发现（Hearthstone Wiki 的 Discover 页 Notes，2026-12-13 读过原页：玩家必须从给的牌里
    /// 选一张；游侠斥候页 Notes：卡面写「Discover」的都算）。普通对局的原卡不动。
    /// </summary>
    internal static class CorrectedTracking
    {
        [LeagueCard("DS1_184", 1047, Version = "0cbca14061aa", Corrected = true)]
        internal static void Configure(Card card)
        {
            card.Power = new Power { PowerTask = new CustomTask(OpenChoice) };
        }

        // 上游行为的原样（牌顶三张进备选区、开选择），加上按发现记：MarkDiscover 由这里的开选择点做，
        // league-discover-event 的扫描在 OfferPreparations 表里对不上这一路，卡的 proof（card-DS1_184）钉事件。
        private static void OpenChoice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var deck = controller.DeckZone;
            if (deck.IsEmpty) return;
            var ids = new List<int>(3);
            for (int i = 0; i < 3 && deck.Count != 0; i++)
            {
                IPlayable entity = deck.Remove(deck.TopCard);
                ids.Add(entity.Id);
                controller.SetasideZone.Add(entity);
            }
            using (game.Facts.ChoiceOffers())
                Generic.CreateChoice(controller, source, ChoiceType.GENERAL, ChoiceAction.HAND, ids);
            // 卡面说「发现」：这次选择按发现记，答完发「在你发现一张牌后」。
            if (controller.Choice != null) game.Facts.MarkDiscover(controller.Choice);
        }
    }
}
