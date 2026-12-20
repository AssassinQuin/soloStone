using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 忙碌机器人（WORK_002）：「战吼：使你攻击力为1的随从获得+1/+1。」
    /// 「攻击力为1」看结算时场上的当前攻击力（光环、加成都算在内），范围是本方战场上能互动的随从（BoardZone.Interactable，
    /// 休眠的不算）。战吼结算时它自己已经在场上，所以它要是正好 1 点攻击也在内。
    /// </summary>
    internal static class BusyBot
    {
        internal const int DbfId = 110751;

        private static readonly Enchant PlusOnePlusOne = new Enchant(Effects.Attack_N(1), Effects.Health_N(1));

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 344126b409c3）。
        [LeagueCard("WORK_002", 110751, Version = "344126b409c3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                foreach (Minion minion in c.BoardZone.Interactable)
                    if (minion.AttackDamage == 1) PlusOnePlusOne.ActivateTo(minion);
            }) };
        }
    }
}
