using System.Linq;
using SabberStoneCore.Actions;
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
    /// 银樽海韵（VAC_520，dbf 106369）：1 费法术。「造成$2点伤害，随机分配到所有敌方随从身上。
    /// （还剩3杯！）」2 点分成两下 1 点的随机打击（每下吃法强，照复仇之怒的口径）打给敌方随从；
    /// 结算后把下一杯放进手牌：VAC_520 → VAC_520t（还剩2杯）→ VAC_520t2（最后一杯）→ 到头。
    /// 杯数的口径含本杯：所以一共三杯。没有敌方随从时不造成伤害，下一杯照给。
    /// </summary>
    internal static class SeabreezeChalice
    {
        internal const int DbfId = 106369;
        internal const int SecondDbfId = 106370;   // VAC_520t 还剩2杯
        internal const int LastDbfId = 106371;     // VAC_520t2 最后一杯

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 035bff2e156c）。
        [LeagueCard("VAC_520", 106369, Version = "035bff2e156c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(DrinkAndPour) };
        }
        // VAC_520t 与上一张卡共用行为：转发包装，指纹钉 e7f21e7a7c39。
        [LeagueCard("VAC_520t", 106370, Version = "e7f21e7a7c39")]
        internal static void Configure_VAC520t(Card card) => Configure(card);
        // VAC_520t2 与上一张卡共用行为：转发包装，指纹钉 992d5fbef7b1。
        [LeagueCard("VAC_520t2", 106371, Version = "992d5fbef7b1")]
        internal static void Configure_VAC520t2(Card card) => Configure(card);

        // 三杯共用一个行为：随机两下 1 点（吃法强），然后下一杯进手牌（最后一杯没有下一杯）。
        internal static void DrinkAndPour(Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
            Minion[] enemies = c.Opponent.BoardZone.Interactable;
            for (int i = 0; i < 2 && enemies.Length > 0; i++)
                ctx.Damage(enemies[g.Random.Next(enemies.Length)].Id, 1, spellDamage: true);

            string next = s.Card.Id switch
            {
                "VAC_520" => "VAC_520t",
                "VAC_520t" => "VAC_520t2",
                _ => null
            };
            if (next != null && !c.HandZone.IsFull)
                Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(next)));
        }
    }
}
