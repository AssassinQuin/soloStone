using System;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 打出时判定的三个关键字。规则出处是 Hearthstone Wiki 的 Finale、Quickdraw、Manathirst 三页。效果在结算的时候调这里，别处不用再写判断。
    /// <para>终场（Finale）：打出这张牌以后剩下的法力值是 0。看这张牌现在的费用，不看印出来的；不要求真的花了法术
    /// （0 费的牌在剩 0 费时打出也算）；由效果施放的法术也判，施放的人当时剩 0 费就算。</para>
    /// <para>法力渴求（X）：持有者有 X 个法力水晶。永久水晶才算，临时法力不算；被锁住的（过载的）也算；不用留着不花。
    /// 随从和武器只有从手里打出才算（战吼本来就只在打出时发生）；法术由效果施放时也算。</para>
    /// <para>快速射击（Quickdraw）：这张牌是这一回合进的手牌，并且是从手里打出的。抽到、生成或发现、回手、被偷或换进手牌都算；
    /// 开局发起来的手牌不算，先手换牌换进来的在他第一回合算；由效果施放或重复施放的法术不算（没有「打出」）。</para>
    /// </summary>
    internal static class KeywordRules
    {
        public static bool Finale(Controller controller) => controller.RemainingMana == 0;

        public static bool Manathirst(Controller controller, int crystals) => controller.BaseMana >= crystals;

        // 这张牌进手牌时的回合数加一（所以 0 是没记过，比如开局发起来的手牌）。
        internal const GameTag EnteredHandTurn = (GameTag)31510;

        /// <summary>这张牌是不是这一回合进的手牌（快速射击的前一半）。列目标的时候只看这一半：那时还没开始打出。</summary>
        public static bool EnteredHandThisTurn(IPlayable card) => card[EnteredHandTurn] == card.Game.Turn + 1;

        public static bool Quickdraw(IPlayable card) =>
            EnteredHandThisTurn(card) && card.Game.Facts.PlayingEntity == card.Id;

        // 进手牌的时候记一下回合。开局发牌（BEGIN_DRAW 那一步）发起来的不记，换牌换进来的记，所以先手换进来的在他第一回合算。
        internal static void OnHandEntry(IPlayable card)
        {
            if (card.Game.Step == Step.BEGIN_DRAW) card[EnteredHandTurn] = 0;
            else card[EnteredHandTurn] = card.Game.Turn + 1;
        }

        /// <summary>
        /// 「快速射击：改为对所有敌人」这类牌的目标：这张牌是这回合进手牌的，就没有目标（卡面上不出箭头）。
        /// 配 REQ_TARGET_IF_AVAILABLE：不是快速射击时，有合法目标就必须选，没有就照常打出。
        /// </summary>
        internal static void QuickdrawReplacesTarget(Card card) =>
            card.SourceTargetingAvailabilityPredicate = source => !EnteredHandThisTurn(source);

        /// <summary>「法力渴求（X）：…」带目标的牌：渴求没满足时没有目标，满足时和普通的可选目标一样。</summary>
        internal static void ManathirstTarget(Card card, int crystals) =>
            card.TargetingAvailabilityPredicate = (c, _) => Manathirst(c, crystals);

        // 「法力渴求（X）：…」在卡面上是独立于「战吼：」的一句，不是战吼句的一部分：出牌路径在战吼段
        // 结束后单跑这一行（读点在 PlayCard 的战吼段末尾）。「战吼触发两次」（Brann、时空领主戴欧斯
        // TIME_064）翻倍的是战吼句——链上加牌进两张、伤害和护甲只结算一次，实测口径来自重演
        // game-2026_12_21_21_06_05-19 第 90/91 步的手牌数与英雄状态。
        private static readonly Dictionary<int, ISimpleTask> ManathirstPlays = new();

        /// <summary>登记随从打出时单跑一次的法力渴求行（战吼翻倍不乘这一半）。</summary>
        internal static void DeclareManathirstPlay(Card card, ISimpleTask task) => ManathirstPlays[card.AssetId] = task;

        /// <summary>随从打出结算的战吼段末尾调用：登记过的法力渴求行在这里跑，且只跑一次。</summary>
        internal static void RunManathirstPlay(Controller c, Minion source, IPlayable target)
        {
            if (ManathirstPlays.TryGetValue(source.Card.AssetId, out var task))
                task.Process(c.Game, c, source, target, null);
        }
    }
}
