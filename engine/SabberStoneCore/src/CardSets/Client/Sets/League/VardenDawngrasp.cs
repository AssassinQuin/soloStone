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
    /// 瓦尔登·晨拥（BAR_748，dbf 63261）：4 费随从。「战吼：冻结所有敌方随从。如果敌方随从已被冻结，
    /// 则改为对其造成4点伤害。」逐个敌方随从（不含休眠/不可互动）分支：已冻结的吃 4 点战吼伤害
    /// （战吼不吃法强），没冻结的打上冻结标签。
    /// </summary>
    internal static class VardenDawngrasp
    {
        internal const int DbfId = 63261;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c2ae7ba49081）。
        [LeagueCard("BAR_748", 63261, Version = "c2ae7ba49081")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var ctx = new EffectContext(g, c.Id, s.Id, t?.Id, k);
                foreach (Minion minion in c.Opponent.BoardZone.Interactable)
                {
                    if (minion[GameTag.FROZEN] != 0) ctx.Damage(minion.Id, 4);
                    else minion[GameTag.FROZEN] = 1;
                }
            }) };
        }
    }
}
