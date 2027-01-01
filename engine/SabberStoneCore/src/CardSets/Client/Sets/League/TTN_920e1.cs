// 出其不意（TTN_920e1）单卡行为文件：+3 攻击附魔，无失效条件（Give 口径，永久）。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97714）；隐形力场（TTN_920t6）施放时挂它。
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>出其不意（TTN_920e1）：+3 攻击，无失效条件（永久）。</summary>
    internal static class ElementOfSurprise
    {
        [LeagueCard("TTN_920e1", 97714, Version = "a5c267180751")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3)) };
        }
    }
}
