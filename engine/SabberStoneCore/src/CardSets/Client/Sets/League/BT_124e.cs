using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class CorsairCache
    {

        // 衍生附魔：武器 +1/+1（攻击 +1，耐久 +1）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7349acc688d1）。
        [LeagueCard("BT_124e", 57943, Version = "7349acc688d1")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(
                Effects.Attack_N(1),
                new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) };
        }
    }
}
