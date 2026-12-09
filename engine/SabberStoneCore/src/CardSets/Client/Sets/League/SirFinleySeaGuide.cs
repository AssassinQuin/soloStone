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
    /// 海中向导芬利爵士（TSC_908，dbf 71781）：联赛新卡，1 费 1/3 鱼人。
    /// 「战吼：用你的手牌换牌库底的牌。」n = 手牌和牌库张数较小的那个；换的实体不动复本：
    /// 牌库底 n 张进手牌（牌库最底那张落在手牌最右边），手牌左起 n 张落到牌库底
    /// （手牌最右那张落到牌库最底下），多出的手牌原位保留；手牌或牌库为空时什么都不做。
    /// 走各区的 Remove/Add 正路：离开的区撤掉区专属触发，进来的区重新激活，
    /// 手牌费用光环（RefreshHandAuras）随进出重算，整次交换包在手牌的
    /// BeginCardStateMutation 里（任务数量只看前后，不看中间态，写法同 SwapRules.ShuffleHands）。
    /// </summary>
    internal static class SirFinleySeaGuide
    {
        internal const int DbfId = 71781;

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
            int n = Math.Min(hand.Count, deck.Count);
            if (n == 0) return;

            // 先取好要动的实体再动区，避免边删边找下标。
            var fromDeck = new IPlayable[n];       // 自底往上：fromDeck[0] 是牌库最底那张
            for (int i = 0; i < n; i++) fromDeck[i] = deck[i];
            var fromHand = new IPlayable[n];       // 自左往右：fromHand[n - 1] 是手牌最右那张
            for (int i = 0; i < n; i++) fromHand[i] = hand[i];

            using (hand.BeginCardStateMutation())
            {
                foreach (IPlayable card in fromHand) hand.Remove(card);
                foreach (IPlayable card in fromDeck) deck.Remove(card);
                // 牌库最底那张进手牌最右边：从右往左逐张补到手上（每次都补在当前末尾）。
                for (int i = n - 1; i >= 0; i--) hand.Add(fromDeck[i], n - 1 - i);
                // 手牌最右那张落到牌库最底下：从左往右逐张插到最底（每次都插在下标 0）。
                for (int i = 0; i < n; i++) deck.Add(fromHand[i], 0);
            }
        }
    }
}
