using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Hellion
    {

        // 更智能的伺服器（SC_412e2，dbf 113857）：「+2攻击力和突袭。」恶蝠光环挂的附魔。
        [LeagueCard("SC_412e2", 113857, Version = "4b304079fcbc")]
        internal static void ConfigureSmarterServos(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Rush) };
        }
    }
}
