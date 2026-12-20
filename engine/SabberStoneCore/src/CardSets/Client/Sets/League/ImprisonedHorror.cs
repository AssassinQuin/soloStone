using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 被禁锢的恐魔（TTN_462，dbf 97614）：「在本局对战中，你每在你的回合受到一点伤害，本牌的
    /// 法力值消耗便减少（1）点。」费用修正用引擎的可变费用光环（AdaptiveCostEffect，巨人一族同一个
    /// 写法）：每次读费用都从对局历史事实里现算——自己英雄在自己回合受到的伤害总和（含护甲吃掉的，
    /// 和任务线的「受到伤害」一致），进手牌之前的伤害也算数。文本的「受到一点伤害」按英雄计；
    /// 随从受伤不计。
    /// </summary>
    internal static class ImprisonedHorror
    {
        internal const int DbfId = 97614;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 519d72d3e1ee）。
        [LeagueCard("TTN_462", 97614, Version = "519d72d3e1ee")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.Damage().Where(f => f.VictimType == CardType.HERO
                    && f.VictimControllerId == p.Controller.Id
                    && f.ActiveControllerId == p.Controller.Id).Sum(f => f.Amount)) };
        }
    }
}
