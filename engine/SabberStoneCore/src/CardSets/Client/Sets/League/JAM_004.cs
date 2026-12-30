// 镂骨恶犬（JAM_004）的溅射由战斗结算在主目标受伤前锁定相邻随从。
using SabberStoneCore.Actions;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class HollowHound
    {
        [LeagueCard("JAM_004", 94735, Version = "64cf86dc4694")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 突袭和吸血随卡表装载，溅射以恶犬为伤害来源。
            card.Tags[CombatRules.Cleave] = 1;
        }
    }
}
