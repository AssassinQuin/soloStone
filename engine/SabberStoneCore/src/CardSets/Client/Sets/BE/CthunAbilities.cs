using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class CthunAbilities
    {
 internal static void Configure(Card card) { card.Implemented = true; }
        // 克苏恩的领域（BE_013t2）挂在友方随从身上的厌憎（BE_013t2e1）：卡面「+2/+2」（cards.zh.json BE_013t2e1
        // 行「厌憎：+2/+2」）。旧的 +2/+3 是数值误读——记录真相（2026-12-19 库 game-2026_12_19_10_50_36-01
        // 第 22 步，0 基 21）：领域的两次加成落进两只狂热者，2/2 → 4/4，一分血都不多。
        internal static void ConfigureDomain(Card card)
        {
            Configure(card);
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
        }
    }
}
