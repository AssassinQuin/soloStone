// 海加尔山之战（WON_041t2）只强化施法者战场上的随从。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class BattleForMountHyjal
    {
        [LeagueCard("WON_041t2", 103178, Version = "53dccdcc2487")]
        internal static void Configure(Card card)
        {
            ChromieTimehopper.ConfigureEpoch(card, new ApplyEffectTask(EntityType.MINIONS, Effects.AttackHealth_N(2)));
        }
    }
}
