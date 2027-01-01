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
    internal static partial class FinalShowdown
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ce57a70a45d4）。
        [LeagueCard("SW_039", 64375, Version = "4c0bb1cebf46")]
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
    }
}
