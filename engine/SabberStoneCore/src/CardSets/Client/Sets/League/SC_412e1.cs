using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Hellion
    {

        // 智能伺服器（SC_412e1，dbf 113856）：「+1攻击力。」恶火光环挂的附魔。
        [LeagueCard("SC_412e1", 113856, Version = "f2143b9330aa")]
        internal static void ConfigureServos(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
        }
    }
}
