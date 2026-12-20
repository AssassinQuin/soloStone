using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 号令元素任务线（SW_031，dbf 64322）：1 费的萨满传说任务线，三段每段各是一张任务牌（三段的
    /// QUEST 462、QUESTLINE 1725、任务线标记 1192 都在各自的行为行里，出牌路径在加载时就认出任务）。
    /// 文本（以卡表为准）：
    ///   SW_031  号令元素：「任务线：使用三张过载牌。奖励：解锁你过载的法力水晶。」
    ///   SW_031t 搬移磐石：「任务线：使用三张过载牌。奖励：召唤一个3/3并具有嘲讽的元素。」
    ///   SW_031t2 驯服火焰：「任务线：使用两张过载牌。奖励：风暴召唤者布鲁坎。」
    /// 换段走引擎的任务线机制（QuestDefinition.Register：前两段 NextStepIntoPlay 装下一段，最后一段
    /// CardToHand 把布鲁坎送进手牌；手满等空位，照卡牌奖励的走法）：完成一段后下一段由 QuestRules
    /// 直接装进任务位，不用费用、不经手牌；完成的那张过载牌不数进下一段（触发器装上时事件快照已取，
    /// 完成事件的分发不会落到新段上）。
    /// 进度：每张己方从手里打出的过载牌推进一格（PLAY_CARD 触发、OVERLOAD 标签判过载牌——任务在
    /// 任务位时触发器才活着）。前两段的即时奖励由本模块在完成时补发：
    ///   SW_031：解锁你过载的法力水晶（OVERLOAD_LOCKED 本回合锁住的与 OVERLOAD_OWED 下回合欠的都清零，
    ///           Overdraft 页同一口径）；完成那张过载牌自己的过载照常落在解锁之后（出牌事件先于法术结算）。
    ///   SW_031t：召唤 3/3 嘲讽元素活体土石（SW_031t8，白板，标签在行里）；满场时能召几只召几只
    ///           （SummonTask 的规则，直接 SummonBlock 在满场会抛 ZoneException）。
    /// 风暴召唤者布鲁坎（SW_031t7，dbf 67752）：5 费 7/7，战吼「在本局对战的剩余时间内，你的法术施放两次」
    /// ——战吼把玩家效果附魔 SW_031t7e 挂给玩家（本局有效，布鲁坎退场也不撤；TheDemonSeed 的塔姆辛同一条路）。
    /// 风暴召唤者（SW_031t7e，dbf 70170）：「Spells cast twice.」——本方施放法术时（CAST_SPELL、法术结算
    /// 之前，FastExecution）给它记上「还要再结算一遍」，收尾走引擎自己的重复施放流程（阳光汲取者莱妮莎
    /// SunsapperLynessa 同一条路）。奥秘、任务不走这条收尾流程，不会施放两次。
    /// 规则出处（Hearthstone Wiki 的 Command the Elements 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 卡面与卡表行一致。
    /// </summary>
    internal static class CommandTheElements
    {
        internal const int DbfId = 64322;
        internal const int StageTwoDbfId = 64323;
        internal const int StageThreeDbfId = 64324;
        internal const int BrukanDbfId = 67752;
        internal const int StormcallerEnchantDbfId = 70170;
        internal const int LivingEarthDbfId = 68136;
        internal const string StageTwoId = "SW_031t";
        internal const string StageThreeId = "SW_031t2";
        internal const string BrukanId = "SW_031t7";
        internal const string StormcallerEnchantId = "SW_031t7e";
        internal const string LivingEarthId = "SW_031t8";

        [LeagueCard("SW_031", DbfId, Version = "db6490523c36")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            QuestDefinition.Register(new QuestDefinition(DbfId, 3,
                QuestRewardKind.NextStepIntoPlay, StageTwoId));
            card.Power = new Power { Trigger = OverloadPlayTrigger };
        }

        // 搬移磐石（SW_031t，dbf 64323）：第二段，三张过载牌，奖励召唤活体土石并装下一段。
        [LeagueCard(StageTwoId, StageTwoDbfId, Version = "569bc27e9aaf")]
        internal static void ConfigureStageTwo(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            QuestDefinition.Register(new QuestDefinition(StageTwoDbfId, 3,
                QuestRewardKind.NextStepIntoPlay, StageThreeId));
            card.Power = new Power { Trigger = OverloadPlayTrigger };
        }

        // 驯服火焰（SW_031t2，dbf 64324）：第三段，两张过载牌，奖励布鲁坎进手牌（QuestDefinition 送）。
        [LeagueCard(StageThreeId, StageThreeDbfId, Version = "6f4ff3c5d0bb")]
        internal static void ConfigureStageThree(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            QuestDefinition.Register(new QuestDefinition(StageThreeDbfId, 2,
                QuestRewardKind.CardToHand, BrukanId));
            card.Power = new Power { Trigger = OverloadPlayTrigger };
        }

        // 三段同一个进度触发：己方打出的过载牌推进一格（任务不在任务位时触发器不在，自然不动）。
        private static Trigger OverloadPlayTrigger => new Trigger(TriggerType.PLAY_CARD) {
            TriggerSource = TriggerSource.FRIENDLY,
            Condition = new SelfCondition(p => p[GameTag.OVERLOAD] > 0),
            SingleTask = Progress
        };

        // 一张己方打出的过载牌推进一格；完成时补发本段自己的即时奖励（换段由 QuestRules 先装进任务位；
        // 任务已离场就不再补）。
        private static readonly ISimpleTask Progress = new CustomTask((g, c, s, t, k) => {
            if (!(t is IPlayable played) || played.Controller != c) return;
            new EffectContext(g, c.Id, s.Id, played.Id, k).AdvanceQuest();
            var spell = (Spell)s;
            if (spell.Zone == c.SecretZone) return;                     // 还没完成
            switch (s.Card.AssetId)
            {
                case DbfId:                                             // 号令元素：解锁过载的法力水晶
                    c.OverloadLocked = 0;
                    c.OverloadOwed = 0;
                    break;
                case StageTwoDbfId:                                     // 搬移磐石：召唤活体土石
                    if (!c.BoardZone.IsFull)
                        Generic.SummonBlock(g, (Minion)Entity.FromCard(c, Cards.FromId(LivingEarthId)), -1, null);
                    break;
            }
        });

        // 风暴召唤者布鲁坎（SW_031t7，dbf 67752）：5 费 7/7。「战吼：在本局对战的剩余时间内，你的法术施放两次。」
        [LeagueCard(BrukanId, BrukanDbfId, Version = "ee4067ea4dbc")]
        internal static void ConfigureBrukan(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
                new EffectContext(g, c.Id, s.Id).AddPlayerEffect(StormcallerEnchantId)) };
        }

        // 风暴召唤者（SW_031t7e，dbf 70170）：玩家效果附魔「Spells cast twice.」。挂在玩家身上，本局有效；
        // 本方施放法术时（结算之前）记上「还要再结算一遍」，收尾走引擎的重复施放流程（莱妮莎同一条路）。
        [LeagueCard(StormcallerEnchantId, StormcallerEnchantDbfId, Version = "c76337515e01")]
        internal static void ConfigureStormcaller(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    FastExecution = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (!(target is Spell spell)) return;
                        spell[RepeatRules.Remaining] = 1;
                        spell[RepeatRules.Origin] = source.Id;
                    })
                }
            };
        }

        // 活体土石（SW_031t8，dbf 68136）：3 费 3/3 嘲讽元素，白板（嘲讽、种族、数值都在定义行里），只登记。
        [LeagueCard(LivingEarthId, LivingEarthDbfId, Version = "4ffae6da2170")]
        internal static void ConfigureLivingEarth(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
