// 流放者奥图里斯（BT_937）：现代印制版流放者奥图里斯，挂在 AFTER_PLAY_CARD 触发 + 出牌史位置判定上。
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 流放者奥图里斯（BT_937，dbf 56652）：4 费 4/2 恶魔猎手传奇随从（现代印制版；TOY_401t2 是同一张卡的
    /// 初版印刷，行为同一条路）。
    /// 卡面文本「在你使用最左或最右边的一张手牌后，对所有敌人造成1点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Altruis the Outcast 页，下载原页读过）：页面无 Rulings/Notes，
    /// hidden 标签「Triggered effect - after you play a card」确认触发点是打出事件。按卡面文本实现。
    /// 读法：不是 OUTCAST 关键字（卡表行没有该标签），是 AFTER_PLAY_CARD（TriggerSource.FRIENDLY，
    /// 只有从手里打出的牌会发）加「打出时刻手牌两端」的位置判定——引擎给每张从手里打出的牌记了出牌史
    /// （Controller.PlayHistory 的 HandPosition/HandCount 在这张牌还在手时取的），触发里按事件里那张牌的
    /// 实体号找它自己的记录判两端；手牌只剩一张时它同时占两个端位。伤害 1 点给全部敌方角色
    /// （EntityType.ENEMIES）。自己从两端打出的那一下不触发自己（触发激活晚于自己的 play 事件）。
    /// </summary>
    internal static class AltruisTheOutcastModern
    {
        [LeagueCard("BT_937", 56652, Version = "eef02736166d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 排除出 Legacy 随机池不需要写：Cards.cs 的随机池过滤已按 LeagueFacts.IsLeagueAdded 排掉新增卡
            // （ExcludeFromLegacyRandomPools 是只读计算属性，骨架模板赋值过它，CS0200）。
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

        // 打出时刻在手牌两端吗：按出牌史里这张牌自己的记录（后往前找实体号；写法同 TOY_401t2）。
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
