using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;


namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 棱彩光束（WW_336）：「对所有敌人造成$3点伤害。每有一个敌方随从，本牌的法力值消耗便减少（1）点。」
    /// 费用是手牌里的自适应费用光环（AdaptiveCostEffect，巨人和「荣耀之战」同一条路），随时按对方战场上
    /// 能互动的随从数（BoardZone.CountInteractable，休眠的不算）重算，最低 0。
    /// 「$3」吃法强，伤害打对方英雄和对方战场的全部随从（EntityType.ENEMIES）。
    /// </summary>
    internal static class PrismaticBeam
    {
        internal const int DbfId = 100121;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e7c3dcddeb6f）。
        [LeagueCard("WW_336", 100121, Version = "e7c3dcddeb6f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.CountInteractable()),
                PowerTask = new DamageTask(3, EntityType.ENEMIES, spellDmg: true)
            };
        }
    }
}
