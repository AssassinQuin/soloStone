using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class NydusWorm
    {

        // 坑道虫的附魔（SC_015e，dbf 116952，卡表里叫 Nydus Network）：抽到的异虫牌费用减 1。
        [LeagueCard("SC_015e", 116952, Version = "9e03cc612f1f")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(1)) };
        }
    }
}
