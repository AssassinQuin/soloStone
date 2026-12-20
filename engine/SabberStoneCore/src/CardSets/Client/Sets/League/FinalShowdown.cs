using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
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
    /// 一决胜负（SW_039，dbf 64375）：任务线（狂野的恶魔猎手传说任务）。
    /// 三个阶段各是一张任务牌，文本（以卡表为准）：
    ///   SW_039（一决胜负）    ：在一回合中抽五张牌。奖励：使抽到的牌法力值消耗减少（1）点。
    ///   SW_039t（汲取动力）    ：在一回合中抽六张牌。奖励：使抽到的牌法力值消耗减少（1）点。
    ///   SW_039t3（关闭传送门）：在一回合中抽六张牌。奖励：屠魔者库尔特鲁斯。
    /// 换段走线上的做法（Questline 页导语，2026-12-13 起引擎照它）：完成一段后下一段由 QuestRules.Advance
    /// 直接装进任务位，不用费用、不经手牌；完成的那张抽牌不数进下一段，之后的抽牌照常数（每张抽牌是
    /// 单独的一次报告，没有超额可带）。最后一段把奖励随从放进手牌（手满等空位，照卡牌奖励）。
    /// 挂接：卡表没有任务标签，Configure 补上 QUEST（462）、QUESTLINE（1725）和任务线标记（1192），
    /// 出牌路径（CastSpell → QuestRules.Install）靠 QUEST 标签认出任务，装进秘闻区并激活本卡的触发器。
    /// 进度：每张己方进手的抽牌推进一格（手满烧掉的抽牌不算，任务在秘闻区里时触发器才活着）；
    /// 任一回合结束时进度清零（「在一回合中」，任一玩家的回合都算、任一玩家的回合结束都清）。
    /// 奖励：前两段完成时把玩家效果附魔 SW_039te（手牌费用 -1 的光环）挂给玩家，由本模块在完成时经
    /// Generic.AddEnchantmentBlock 补挂（QuestDefinition 的奖励是换段，附魔是这一段自己的即时奖励）。
    /// 两段各挂一份，手牌里的牌一共便宜 (2)。线上的奖励只便宜那一段抽到的牌（每段 (1)，见上面的卡表
    /// 文本）；同一回合里连完两段时，第一段抽到的牌也吃到第二段的减费（Final Showdown 页 Notes：
    /// 「While it is not specified in the card texts, if you manage to finish first two Questlines in one turn,
    /// Gain Momentum will also reduce the Cost of cards that were drawn during Final Showdown's phase.」）。
    /// 这里不分是哪一段抽到的，凡进手的牌都便宜——近似。
    /// 第三阶段奖励屠魔者库尔特鲁斯（SW_039t3_t）进手，其战吼把玩家效果附魔 SW_039t3_te 挂给玩家：
    /// 手牌光环费用 -2，本局对战的剩余时间内（近似：线上版本只便宜「抽到的」牌，这里凡进手牌都便宜，
    /// 写法同伊利达雷研习的减费光环）。
    /// </summary>
    internal static class FinalShowdown
    {
        internal const int Stage1DbfId = 64375;
        internal const int Stage2DbfId = 64376;
        internal const int Stage3DbfId = 65243;
        internal const string RewardEnchantId = "SW_039te";
        internal const string KurtrusId = "SW_039t3_t";
        internal const string KurtrusEnchantId = "SW_039t3_te";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ce57a70a45d4）。
        [LeagueCard("SW_039", 64375, Version = "ce57a70a45d4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // QUEST/QUESTLINE/任务线标记（362/1725/1192）由生成器按文本补进定义（见 gen_league_facts.py），
            // 出牌路径在卡牌加载时就认出这是任务（Card.IsQuest 只在加载时算一次）。
            // 前两段：QuestDefinition 的奖励是换段（NextStepIntoPlay），本段自己的即时奖励是 SW_039te，
            // 由 Progress 在完成时补挂。最后一段：屠魔者库尔特鲁斯进手。
            switch (card.AssetId)
            {
                case Stage1DbfId:
                    QuestDefinition.Register(new QuestDefinition(Stage1DbfId, 5,
                        QuestRewardKind.NextStepIntoPlay, "SW_039t"));
                    break;
                case Stage2DbfId:
                    QuestDefinition.Register(new QuestDefinition(Stage2DbfId, 6,
                        QuestRewardKind.NextStepIntoPlay, "SW_039t3"));
                    break;
                case Stage3DbfId:
                    QuestDefinition.Register(new QuestDefinition(Stage3DbfId, 6,
                        QuestRewardKind.CardToHand, KurtrusId));
                    break;
            }
            card.Power = new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.DRAW) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Progress
                },
                new Trigger(TriggerType.TURN_END) {
                    TriggerSource = TriggerSource.ALL, FastExecution = true,
                    SingleTask = ResetProgress
                }) };
        }
        // SW_039t 与上一张卡共用行为：转发包装，指纹钉 f83b346091fe。
        [LeagueCard("SW_039t", 64376, Version = "f83b346091fe")]
        internal static void Configure_SW039t(Card card) => Configure(card);
        // SW_039t3 与上一张卡共用行为：转发包装，指纹钉 17f5bb1f91f9。
        [LeagueCard("SW_039t3", 65243, Version = "17f5bb1f91f9")]
        internal static void Configure_SW039t3(Card card) => Configure(card);

        // 己方进手的抽牌推进一格；完成时补挂本段自己的奖励光环（换段由 QuestRules 先装进任务位；
        // 换段不算抽牌事件，任务位里的下一段由它自己的触发器接着数）。
        private static readonly ISimpleTask Progress = new CustomTask((g, c, s, t, k) => {
            if (!(t is IPlayable drawn) || drawn.Controller != c || drawn.Zone != c.HandZone) return;
            var spell = (Spell)s;
            new EffectContext(g, c.Id, s.Id, drawn.Id, k).AdvanceQuest();
            if (spell.Zone == c.SecretZone) return;                     // 还没完成
            if (s.Card.AssetId != Stage3DbfId)
                Generic.AddEnchantmentBlock(g, Cards.FromId(RewardEnchantId), spell, c);
        });

        // 任一回合结束时进度清零（「在一回合中」）；完成的任务已离场，触发器随之失效。
        private static readonly ISimpleTask ResetProgress = new CustomTask((g, c, s, t, k) => {
            if (s is Spell quest && quest.Zone == c.SecretZone && quest.QuestState is { Completing: false })
                quest[GameTag.QUEST_PROGRESS] = 0;
        });

        // 衍生附魔（阶段奖励）：你的手牌费用 -1 的光环，本局对战的剩余时间内。
        [LeagueCard("SW_039te", 65244, Version = "0176f6969c5d")]
        internal static void ConfigureRewardEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) };
        }

        // 衍生随从屠魔者库尔特鲁斯（SW_039t3_t）：战吼把 SW_039t3_te 挂给玩家（本局的剩余时间内）。
        [LeagueCard("SW_039t3_t", 67541, Version = "3a1bca15671b")]
        internal static void ConfigureKurtrus(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(KurtrusEnchantId, EntityType.CONTROLLER) };
        }

        // 衍生附魔（库尔特鲁斯的战吼）：你的手牌费用 -2 的光环。
        [LeagueCard("SW_039t3_te", 67557, Version = "7b950bd5aeb0")]
        internal static void ConfigureKurtrusEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) };
        }
    }
}
