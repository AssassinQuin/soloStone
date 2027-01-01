using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Rokara
    {

        // 衍生附魔：+1/+1。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5d477089dbf7）。
        [LeagueCard("BAR_847e", 63132, Version = "3b8cb32feadd")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) };
        }
    }
}
