using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 巴罗夫领主（SCH_526）：「战吼：将所有其他随从的生命值变为 1。亡语：对所有随从造成 1 点伤害。」
    /// 生命值变为 1 走引擎自己的 Health SET 1（和「平等」同一条路）：当前生命和上限都记成 1，原来的伤害清零。
    /// 作用在双方战场上除它自己以外的随从上（EntityType.ALLMINIONS_NOSOURCE，读的是 BoardZone 的 Interactable，休眠的不算）。
    /// 亡语结算时它自己已经离场，1 点伤害打的是双方战场上的全部随从。
    /// </summary>
    internal static class LordBarov
    {
        internal const int DbfId = 59411;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4b27de78a844）。
        [LeagueCard("SCH_526", 59411, Version = "4b27de78a844")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new ApplyEffectTask(EntityType.ALLMINIONS_NOSOURCE, Effects.SetMaxHealth(1)),
                DeathrattleTask = new DamageTask(1, EntityType.ALLMINIONS)
            };
        }
    }
}
