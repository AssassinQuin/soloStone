using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WildheartGuff
    {

        // 冰雪绽放（AV_205a，dbf 72839）：卡表文本「获得一个空的法力水晶。」（「Gain an empty Mana Crystal.」），2 费法术，
        // 只作为培育的选项出现（引擎把它放在搁置区，选了才结算）。
        [LeagueCard("AV_205a", 72839, Version = "03a760ba8ef2")]
        internal static void ConfigureIceBlossom(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => Generic.ChangeManaCrystal(c, 1, false)) };
        }
    }
}
