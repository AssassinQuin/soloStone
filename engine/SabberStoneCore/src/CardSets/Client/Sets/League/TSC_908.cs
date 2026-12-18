using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 海中向导芬利爵士（TSC_908，dbf 71781）：联赛卡，1 费 1/3 中立传说鱼人。
    /// 卡表文本「战吼：将你的手牌和牌库底的牌交换。」n = 手牌和牌库张数较小的那个；换的实体不动复本：
    /// 牌库底 n 张进手牌（牌库最底那张落在手牌最右边），手牌左起 n 张落到牌库底
    /// （手牌最右那张落到牌库最底下），多出的手牌原位保留。牌库为空时一张也换不上来：手牌整手落到牌库底，
    /// 什么也不换上来（负责人裁定，2026-12-18，与 Hearthstone Wiki 的 Sir Finley, Sea Guide 页一致——
    /// 2026-12-18 读过原页，Notes：「If Sir Finley, Sea Guide is played with an empty deck, the hand will be placed
    /// into the deck but no cards will be drawn, enabling a player to avoid Fatigue.」；同页补丁 27.0.0.181554：
    /// 手牌进牌库按手牌里的位置顺序，不是进手顺序。此前引擎是「什么都不做」，2026-12-18 改，卡同时转成
    /// 一卡一文件的标准形式）。手牌为空时没有可换的牌，什么都不做。牌库不为空但比手牌少时只换牌库里的张数
    /// （负责人确认，2026-12-18）。这次交换不是抽牌：走区的 Remove/Add，不发抽牌事件（DrawEvent 只在抽牌路径上发），
    /// 抽到时释放、抽牌触发的效果都不发（负责人 2026-12-18）。
    /// 走各区的 Remove/Add 正路：离开的区撤掉区专属触发，进来的区重新激活，
    /// 手牌费用光环（RefreshHandAuras）随进出重算，整次交换包在手牌的
    /// BeginCardStateMutation 里（任务数量只看前后，不看中间态，写法同 SwapRules.ShuffleHands）。
    /// </summary>
    internal static class SirFinleySeaGuide
    {
        [LeagueCard("TSC_908", 71781, Version = "4ac70f28c572")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(SwapHandWithDeckBottom) };
        }

        // 战吼结算时芬利已经离手（在场上），手牌里数的是剩下的牌。
        private static void SwapHandWithDeckBottom(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            HandZone hand = controller.HandZone;
            DeckZone deck = controller.DeckZone;
            if (hand.Count == 0) return;
            // 上来的张数取手牌和牌库里较小的那个；牌库为空时一张也换不上来，手牌整手落下去。
            int up = Math.Min(hand.Count, deck.Count);
            int down = deck.Count == 0 ? hand.Count : up;

            // 先取好要动的实体再动区，避免边删边找下标。
            var fromDeck = new IPlayable[up];        // 自底往上：fromDeck[0] 是牌库最底那张
            for (int i = 0; i < up; i++) fromDeck[i] = deck[i];
            var fromHand = new IPlayable[down];      // 自左往右：fromHand[down - 1] 是手牌最右那张
            for (int i = 0; i < down; i++) fromHand[i] = hand[i];

            using (hand.BeginCardStateMutation())
            {
                foreach (IPlayable card in fromHand) hand.Remove(card);
                foreach (IPlayable card in fromDeck) deck.Remove(card);
                // 牌库最底那张进手牌最右边：从右往左逐张补到手上（每次都补在当前末尾）。
                for (int i = up - 1; i >= 0; i--) hand.Add(fromDeck[i], up - 1 - i);
                // 手牌最右那张落到牌库最底下：从左往右逐张插到最底（每次都插在下标 0）。
                for (int i = 0; i < down; i++) deck.Add(fromHand[i], 0);
            }
        }
    }
}
