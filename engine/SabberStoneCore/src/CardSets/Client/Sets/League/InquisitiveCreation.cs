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
    /// 求知造物（TTN_478，dbf 98136）：4 费随从。「战吼：对所有敌方随从造成1点伤害。
    /// （在本局对战中，你每施放过一个派系的法术都会提升！）」伤害是 1 加施放过的派系种数
    /// （和诺甘农的智慧同一个口径），对每个敌方随从（不含休眠/不可互动）结算，战吼不吃法强。
    /// </summary>
    internal static class InquisitiveCreation
    {
        internal const int DbfId = 98136;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 687fb7e5a232）。
        [LeagueCard("TTN_478", 98136, Version = "687fb7e5a232")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                int amount = 1 + WisdomOfNorgannon.SchoolsCast(c);
                var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                foreach (Minion minion in c.Opponent.BoardZone.Interactable)
                    ctx.Damage(minion.Id, amount);
            }) };
        }
    }
}
