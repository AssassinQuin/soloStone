using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狂暴邪翼蝠（YOD_032）：「在本回合中，你的对手每受到 1 点伤害，本牌的法力值消耗便减少（1）点。」
    /// 手牌里的变动费用走巨人系列的 AdaptiveCostEffect（进手牌时激活，费用读数实时算）。
    /// 回合边界上这个计数只在「当前玩家」的回合结束清零（Game.MainEnd）：自己回合里读到的是对手
    /// 本回合受到的伤害，是准的；对手的回合里读数还留着自己上一回合的余量——那张卡在对手回合
    /// 打不出来，费用读不到，无碍。
    /// </summary>
    internal static class FrenziedFelwing
    {
        internal const int DbfId = 56122;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 235e3f845f72）。
        [LeagueCard("YOD_032", 56122, Version = "235e3f845f72")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.Hero.DamageTakenThisTurn) };
        }
    }
}
