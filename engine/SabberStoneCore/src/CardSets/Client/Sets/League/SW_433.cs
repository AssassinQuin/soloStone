using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 寻求指引任务线（SW_433，dbf 64349）：1 费牧师任务线，卡表文本（cards.zh.json）
    /// 「任务线：使用法力值消耗为（2），（3），（4）的牌各一张。奖励：从你的牌库中发现一张牌。」
    /// 三段（行里的文本以卡表为准）：
    ///   SW_433 寻求指引       → 2、3、4 费各一张；奖励从你的牌库中发现一张牌，下一段「发现虚空碎片」（SW_433t）进手牌；
    ///   SW_433t 发现虚空碎片   → 5、6 费各一张；奖励同上，下一段「照亮虚空」（SW_433t2）进手牌；
    ///   SW_433t2 照亮虚空     → 7、8 费各一张；奖励「圣徒泽瑞拉」（SW_433t3）进手牌。
    /// 圣徒泽瑞拉：5 费 7/7 嘲讽（德莱尼，CARDRACE=2），战吼把「净化的碎片」（SW_433t3a）洗入你的牌库；
    /// 净化的碎片：10 费法术「消灭敌方英雄。」
    /// 规则出处（Hearthstone Wiki，2026-12-13 下载原页读过）：
    ///   Seek Guidance 页 Notes：「Seek Guidance checks the current cost of the played cards.」——按打出那一刻的
    ///   现行费用数，不是印刷费用；该页补丁列表的 21.0.3.91040：「Fixed a bug where Seek Guidance would sometimes
    ///   count the original Cost of cards, instead of the Cost actually paid for the card.」费用的读法用引擎在
    ///   CostRules.CommitPayment 记下的实付费用（TAG_LAST_KNOWN_COST_IN_HAND，打出的那张牌身上带着，
    ///   NirioftheCrater、Blasphemy 读的同一处）。
    ///   Questline 页 Notes：「Questlines cannot be randomly generated.」——五张都 ExcludeFromLegacyRandomPools；
    ///   「Over-achieved progressions are not carried to the next questline's steps.」——每段是新实体，数过的费用自然清零。
    /// 进度：AFTER_PLAY_CARD 只认本方从手牌打出的牌（效果施放不是打出的，和线上「使用」的口径一致），种类不限
    ///   （随从、法术、武器、地标、英雄牌都算）；一个费用只数一张，位图记在任务实体自己的标签上（32700 段）。
    ///   一段凑满，QuestRules.Advance 把任务收进坟场、经 QuestDefinition 的进手牌奖励把下一段送进手牌，
    ///   奖励进手要等手牌有空位（QuestRules 的 q12 等待，与 Questline 页 Notes 的「If the condition for a Questline
    ///   which gives a card as its reward is met when the owner's hand is full, the reward will not enter the player's
    ///   hand until they have free hand space.」一致）。
    ///   近似：线上把下一段直接装进任务位（Questline 页：「Right after the player completes a condition, the
    ///   Questline immediately puts the next step into play.」），本引擎任务线的既有走法是下一段进手牌再打出
    ///   （恶魔之种 SW_091 的写法，tracker 2.1 记着），这里照它。
    /// 「从你的牌库中发现一张牌」：选项是牌库里现有的牌，每个卡牌身份最多一个，最多三个，写法同
    ///   LeagueDiscover.FromDeck；发现的牌不消耗牌库——选中的是一张复制进手牌（写法同月光指引的复制），
    ///   牌库不动；牌库里没有牌就不开选择，后面的步骤照跑。奖励发现的顺序：下一段先进手牌，然后开发现。
    /// 行里已有 QUEST(462)、任务线家族标记(1192)和 QUESTLINE(1725)（生成器按「任务线」文本补齐，
    ///   tools/gen_league_facts.py），出牌路径（CastSpell → QuestRules.Install）在卡牌加载时认出任务；
    ///   QUEST_PROGRESS_TOTAL 由 Install 按 QuestDefinition 的 RequiredProgress 写进实体
    ///   （对应页上的 QUEST_PROGRESS_TOTAL=3/2/2）。任务线是 sidequest（1192），和秘闻、别的任务并存。
    /// </summary>
    internal static class SeekGuidance
    {
        internal const int SeekDbfId = 64349;
        internal const int StageTwoDbfId = 64350;
        internal const int StageThreeDbfId = 64352;
        internal const int XyrellaDbfId = 65723;
        internal const int ShardDbfId = 70897;
        internal const string ShardId = "SW_433t3a";

        // 卡文件自己的内部标签（32700 段：OldGodRules 用到 32702、TitanRules 32703、TTN_960 的 FelFueledTag 32704、
        // AV_258 的 PickedInvocations 32705）：本段任务已经数过的费用，第 n 费是位 1 << (n - LowestCost)。
        private const GameTag CountedCosts = (GameTag)32706;

        private const int LowestCost = 2;

        // 三段各自要求的费用；数组长度就是这一段的 QUEST_PROGRESS_TOTAL。
        private static readonly Dictionary<int, int[]> RequiredCosts = new Dictionary<int, int[]> {
            [SeekDbfId] = new[] { 2, 3, 4 },
            [StageTwoDbfId] = new[] { 5, 6 },
            [StageThreeDbfId] = new[] { 7, 8 }
        };

        private static readonly Dictionary<int, string> NextStage = new Dictionary<int, string> {
            [SeekDbfId] = "SW_433t",
            [StageTwoDbfId] = "SW_433t2",
            [StageThreeDbfId] = "SW_433t3"
        };

        [LeagueCard("SW_433", SeekDbfId, Version = "90700d2cfc1a")]
        internal static void Configure(Card card) => QuestStep(card);

        [LeagueCard("SW_433t", StageTwoDbfId, Version = "de175e549e3e")]
        internal static void ConfigureStageTwo(Card card) => QuestStep(card);

        [LeagueCard("SW_433t2", StageThreeDbfId, Version = "77115daa176d")]
        internal static void ConfigureStageThree(Card card) => QuestStep(card);

        private static void QuestStep(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            QuestDefinition.Register(new QuestDefinition(card.AssetId, RequiredCosts[card.AssetId].Length,
                QuestRewardKind.CardToHand, NextStage[card.AssetId]));
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = ProgressRecipe } };
        }

        // 三段共用的进度配方：推进（按打出那一刻的实付费用）→ 一段凑满就开「从你的牌库中发现」
        // （最后一段不开，圣徒泽瑞拉由 QuestDefinition 直接进手）→ 发现选中的那张的复制进手牌。
        private static readonly ISimpleTask ProgressRecipe = StateTaskList.Suspendable(
            "league/sw-433-seek-guidance/v1",
            new CustomTask(AdvanceByPaidCost),
            new DiscoverThenContinueTask(RewardOffers, BindRewardOffer),
            new CustomTask(GrantDiscoverPick));

        // 打出一张牌：实付费用在这段的要求里且还没数过，就推进一格。每个费用只数一张。
        private static void AdvanceByPaidCost(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (!(t is IPlayable played) || played.Controller != c) return;
            if (!RequiredCosts.TryGetValue(s.Card.AssetId, out int[] costs)) return;
            int cost = played[GameTag.TAG_LAST_KNOWN_COST_IN_HAND];
            if (!costs.Contains(cost)) return;
            int bit = 1 << (cost - LowestCost);
            var quest = (Spell)s;
            if ((quest[CountedCosts] & bit) != 0) return;
            quest[CountedCosts] |= bit;
            QuestRules.Advance(quest);
        }

        // 一段凑满（任务已进坟场）且这一段的奖励是发现，就给出牌库里的选项（每个卡牌身份最多一个，最多三个）；
        // 牌库里没有牌就不开选择，后面的步骤照跑。
        private static Card[] RewardOffers(Game g, Controller c, IEntity s, TaskStack k)
        {
            if (!RewardsByDiscover(s, c)) return Array.Empty<Card>();
            var groups = c.DeckZone.GroupBy(p => p.Card.Identity).Select(grp => grp.ToList()).ToList();
            return DiscoverRealRules.Take(groups, 3, g)
                .Select(grp => grp.Count == 1 ? grp[0] : grp[g.Random.Next(grp.Count)])
                .Select(p => p.Card).ToArray();
        }

        // 选项实体记着它在牌库里的原实体（照 LeagueDiscover.Bind）；这一次选择算一次发现。
        private static void BindRewardOffer(IEntity source, IPlayable offer)
        {
            var c = source.Controller;
            var real = c.DeckZone.FirstOrDefault(p => p.Card.Id == offer.Card.Id);
            if (real == null) return;
            offer[DiscoverRealRules.BoundEntity] = real.Id;
            DiscoverRealRules.CopyDisplay(offer, real);
            DiscoverRealRules.PrepareDiscover(source, offer);
        }

        // 回答后：把选中的那张牌的复制放进手牌（牌库不动——发现不消耗牌库；手牌满就照常规烧掉）。
        private static void GrantDiscoverPick(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            if (!RewardsByDiscover(s, c)) return;
            var offer = k?.Playables?.LastOrDefault();
            if (offer == null || !g.IdEntityDic.TryGetValue(offer[DiscoverRealRules.BoundEntity], out var real)
                || real.Zone != c.DeckZone) return;
            var copy = Entity.FromCard(c, real.Card, new EntityData {
                [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id });
            Generic.AddHandPhase(c, copy);
        }

        // 这次触发的任务是凑满的前两段之一：任务已收进坟场（完成）且它的奖励是发现。
        private static bool RewardsByDiscover(IEntity s, Controller c)
        {
            var quest = s as Spell;
            return quest != null && quest.Zone != c.SecretZone
                && (quest.Card.AssetId == SeekDbfId || quest.Card.AssetId == StageTwoDbfId);
        }

        /// <summary>
        /// 圣徒泽瑞拉（SW_433t3，dbf 65723）：5 费 7/7 嘲讽，卡表文本「嘲讽，战吼：将净化的碎片洗入你的牌库。」
        /// 种族德莱尼是行里的 CARDRACE=2（页面补丁 31.0.0.210009 改的）。数值和嘲讽都在行里，战吼洗入净化的碎片
        /// （写法同 FinalShowdown 的洗下一段）。
        /// </summary>
        [LeagueCard("SW_433t3", XyrellaDbfId, Version = "5b8347cfef57")]
        internal static void ConfigureXyrella(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                Generic.ShuffleIntoDeck(c, s, Entity.FromCard(c, Cards.FromId(ShardId)))) };
        }

        /// <summary>
        /// 净化的碎片（SW_433t3a，dbf 70897）：10 费法术，卡表文本「消灭敌方英雄。」摧毁的是敌方的英雄
        /// （EntityType.OP_HERO），死亡结算把对局收尾（Game.CheckDeadHeroes）。
        /// </summary>
        [LeagueCard("SW_433t3a", ShardDbfId, Version = "dfc8fe786584")]
        internal static void ConfigureShard(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DestroyTask(EntityType.OP_HERO) };
        }
    }
}
