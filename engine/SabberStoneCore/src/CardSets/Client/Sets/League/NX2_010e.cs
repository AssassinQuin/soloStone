using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class DeathBeetle
    {

        // 致命死亡（NX2_010e，dbf 93126，卡表里叫 Deathly）：死亡甲虫的附魔，+4/+4 和冲锋。
        [LeagueCard("NX2_010e", 93126, Version = "7822ff04d0af")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4), Effects.Charge) };
        }
    }
}
