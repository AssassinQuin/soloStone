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
    /// 完成一阶段后下一阶段洗进牌库（真实游戏的任务线走法），最后阶段把奖励随从放进手牌。
    /// 挂接：卡表没有任务标签，Configure 补上 QUEST（462）、QUESTLINE（1725）和任务线标记（1192），
    /// 出牌路径（CastSpell → QuestRules.Install）靠 QUEST 标签认出任务，装进秘闻区并激活本卡的触发器。
    /// 进度：每张己方进手的抽牌推进一格（手满烧掉的抽牌不算，任务在秘闻区里时触发器才活着）；
    /// 任一回合结束时进度清零（「在一回合中」，任一玩家的回合都算、任一玩家的回合结束都清）。
    /// 奖励：前两阶段是玩家效果附魔 SW_039te（手牌费用 -1 的光环）。QuestRules.AddPlayerEffect 只
    /// 激活触发器不激活光环，所以光环由本模块在完成时经 Generic.AddEnchantmentBlock 补挂一份：
    /// 两个阶段各挂一份，抽到的牌一共便宜 (2)，与线上版本的第二阶段奖励「快速移动：费用减少(2)」
    /// 等值（近似的搭法，见批注报告）。第三阶段奖励屠魔者库尔特鲁斯（SW_039t3_t）进手，
    /// 其战吼把玩家效果附魔 SW_039t3_te 挂给玩家：手牌光环费用 -2，本局对战的剩余时间内
    /// （近似：线上版本只便宜「抽到的」牌，这里凡进手牌都便宜，写法同伊利达雷研习的减费光环）。
    /// </summary>
    internal static class FinalShowdown
    {
        internal const int Stage1DbfId = 64375;
        internal const int Stage2DbfId = 64376;
        internal const int Stage3DbfId = 65243;
        internal const int RewardEnchantDbfId = 65244;
        internal const int KurtrusDbfId = 67541;
        internal const int KurtrusEnchantDbfId = 67557;
        internal const string RewardEnchantId = "SW_039te";
        internal const string KurtrusId = "SW_039t3_t";
        internal const string KurtrusEnchantId = "SW_039t3_te";

        // 阶段完成后的追加：下一阶段洗进牌库（最后阶段没有）+ 补挂奖励光环（最后阶段没有）。
        private static readonly Dictionary<int, string> NextStage = new Dictionary<int, string> {
            [Stage1DbfId] = "SW_039t",
            [Stage2DbfId] = "SW_039t3"
        };

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // QUEST/QUESTLINE/任务线标记（362/1725/1192）由生成器按文本补进定义（见 gen_league_facts.py），
            // 出牌路径在卡牌加载时就认出这是任务（Card.IsQuest 只在加载时算一次）。
            switch (card.AssetId)
            {
                case Stage1DbfId:
                    QuestDefinition.Register(new QuestDefinition(Stage1DbfId, 5,
                        QuestRewardKind.PlayerEffect, RewardEnchantId));
                    break;
                case Stage2DbfId:
                    QuestDefinition.Register(new QuestDefinition(Stage2DbfId, 6,
                        QuestRewardKind.PlayerEffect, RewardEnchantId));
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

        // 己方进手的抽牌推进一格；完成时把下一阶段洗进牌库、补挂奖励光环。
        private static readonly ISimpleTask Progress = new CustomTask((g, c, s, t, k) => {
            if (!(t is IPlayable drawn) || drawn.Controller != c || drawn.Zone != c.HandZone) return;
            var spell = (Spell)s;
            new EffectContext(g, c.Id, s.Id, drawn.Id, k).AdvanceQuest();
            if (spell.Zone == c.SecretZone) return;                     // 还没完成
            if (NextStage.TryGetValue(s.Card.AssetId, out string next))
                Generic.ShuffleIntoDeck(c, spell, Entity.FromCard(c, Cards.FromId(next)));
            if (s.Card.AssetId != Stage3DbfId)
                Generic.AddEnchantmentBlock(g, Cards.FromId(RewardEnchantId), spell, c);
        });

        // 任一回合结束时进度清零（「在一回合中」）；完成的任务已离场，触发器随之失效。
        private static readonly ISimpleTask ResetProgress = new CustomTask((g, c, s, t, k) => {
            if (s is Spell quest && quest.Zone == c.SecretZone && quest.QuestState is { Completing: false })
                quest[GameTag.QUEST_PROGRESS] = 0;
        });

        // 衍生附魔（阶段奖励）：你的手牌费用 -1 的光环，本局对战的剩余时间内。
        internal static void ConfigureRewardEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) };
        }

        // 衍生随从屠魔者库尔特鲁斯（SW_039t3_t）：战吼把 SW_039t3_te 挂给玩家（本局的剩余时间内）。
        internal static void ConfigureKurtrus(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask(KurtrusEnchantId, EntityType.CONTROLLER) };
        }

        // 衍生附魔（库尔特鲁斯的战吼）：你的手牌费用 -2 的光环。
        internal static void ConfigureKurtrusEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) };
        }
    }
}
