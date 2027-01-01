using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Hellion
    {

        // 恶蝠（SC_412t，dbf 113858）：4 费 4/4 圣骑士稀有机械。「你的其他随从具有+2攻击力和突袭。」
        // 同款光环，效果走 SC_412e2；突袭照引擎给关键字的惯例用 SET（Ravitz 的光环给突袭同一条路）。
        [LeagueCard("SC_412t", 113858, Version = "9bdbbef3ff84")]
        internal static void ConfigureHellbat(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, SmarterServos) };
        }
    }
}
