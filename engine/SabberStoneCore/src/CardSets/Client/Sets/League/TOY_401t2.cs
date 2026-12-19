using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 流放者奥图里斯（TOY_401t2，dbf 102321）：3 费 3/2 的传奇随从，初版印刷，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Altruis the Outcast 页，2026-12-19 下载原页读过）：卡面
    /// 「After you play the left- or right-most card in your hand, deal 1 damage to all enemies.」；
    /// 补丁记录「Patch 17.0.0.44222 (2020-03-26): Added.」（上线 3 费 3/2）、「Patch 17.0.2.45932
    /// (2020-04-20): Now costs 4 (Up from 3).」+「Now has 4 attack (Up from 3).」——现代印制版 BT_937
    /// 是 4 费 4/2。
    /// 「打出」是出牌路径的事件（AFTER_PLAY_CARD，只有从手里打出的牌会发——和零售「a card-playing
    /// trigger fires only for a card played directly from the hand」的口径一致，PITFALLS 引的同一句）；
    /// 「最左或最右」判打出时刻的位置：引擎给每张从手里打出的牌记了出牌史（Controller.PlayHistory 的
    /// PlayHistoryEntry，HandPosition/HandCount 在这张牌还在手时取的），触发里按事件里那张牌的实体号
    /// 找它自己的记录判两端。手牌只剩一张时它在两个端位（0 == 数-1），照判。这张随从自己从两端打出
    /// 也触发（它进场后出牌事件才发）。伤害 1 点给全部敌方角色（DamageTask ENEMIES）。
    /// </summary>
    internal static class AltruisTheOutcast
    {
        internal const int DbfId = 102321;

        [LeagueCard("TOY_401t2", DbfId, Version = "3e2f3bdb66f6")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(played => FromEdgePosition(played)),
                    SingleTask = new DamageTask(1, EntityType.ENEMIES)
                }
            };
        }

        // 打出时刻在手牌两端吗：按出牌史里这张牌自己的记录（后往前找实体号）。
        private static bool FromEdgePosition(IPlayable played)
        {
            var history = played.Controller.PlayHistory;
            for (int i = history.Count - 1; i >= 0; i--)
            {
                if (history[i].SourceId != played.Id) continue;
                return history[i].HandPosition == 0 || history[i].HandPosition == history[i].HandCount - 1;
            }
            return false;
        }
    }
}
