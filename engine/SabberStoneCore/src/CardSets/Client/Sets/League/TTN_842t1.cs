// 尤顿的迅捷（TTN_842t1）单卡行为文件：玩家级持续附魔，对敌人施放你每回合抽到的第一张法术的复制。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 101096）；本体永恒者尤顿（TTN_842）的战吼挂它。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>尤顿的迅捷（TTN_842t1）：玩家级持续附魔，对敌人施放你每回合抽到的第一张法术的复制。</summary>
    internal static class JotunSwiftness
    {
        /// <summary>私有标签：最近一次尤顿施放复制的回合号（联赛私有标签段）。</summary>
        private const GameTag LastCastTurn = (GameTag)32331;

        [LeagueCard("TTN_842t1", 101096, Version = "02f75368891e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.DRAW) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(CastFirstSpellCopy)
                }
            };
        }

        // 抽牌事件：事件目标 t 是刚抽到的牌。法术且进了手牌才施放；每回合第一张由回合号标记判。
        private static void CastFirstSpellCopy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Playable drawn) || drawn.Zone != drawn.Controller.HandZone) return;
            if (!(drawn is Spell)) return;
            if (s[LastCastTurn] == g.Turn) return;
            s[LastCastTurn] = g.Turn;
            LeagueMageCasts.Cast(g, c, s, drawn.Card, LeagueMageCasts.EnemyCandidates(c));
        }
    }
}
