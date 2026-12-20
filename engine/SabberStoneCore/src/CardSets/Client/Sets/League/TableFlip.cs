using SabberStoneCore.Enchants;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 掀桌（TOY_883，dbf 105097）：「对所有敌方随从造成 $3 点伤害。你每有一张其他手牌，本牌的
    /// 法力值消耗便减少（1）点。」伤害吃法强；费用修正是引擎的可变费用光环（裂盾一击同一个写法）：
    /// 每次读费用都现算「手牌里的其他牌」张数（手里的本牌自己不计，最低 0 费）。
    /// </summary>
    internal static class TableFlip
    {
        internal const int DbfId = 105097;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 59697dbe593a）。
        [LeagueCard("TOY_883", 105097, Version = "59697dbe593a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Aura = new AdaptiveCostEffect(p => System.Math.Max(0, p.Controller.HandZone.Count - 1)),
                PowerTask = new DamageTask(3, EntityType.OP_MINIONS, true) };
        }
    }
}
