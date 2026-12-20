using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 野火（BAR_546，dbf 63062）：1 费法术。「在本局对战中，你的英雄技能造成的伤害增加1点。」
    /// 每次施放给英雄挂一张 BAR_546e（HEROPOWER_DAMAGE +1 的永久附魔，叠加）；英雄技能
    /// 造伤时 Generic.DamageCharFunc 会把 Hero.HeroPowerDamage 加进去。可以多次施放，逐张叠。
    /// </summary>
    internal static class Wildfire
    {
        internal const int DbfId = 63062;
        internal const int EnchantmentDbfId = 63063;   // BAR_546e 英雄技能伤害 +1（可以叠，每次施放各挂一张）

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3586e5e3f816）。
        [LeagueCard("BAR_546", 63062, Version = "3586e5e3f816")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddEnchantmentTask("BAR_546e", EntityType.HERO) };
        }

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3d3e532fc9d9）。
        [LeagueCard("BAR_546e", 63063, Version = "3d3e532fc9d9")]
        internal static void ConfigureEnchantment(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 1) };
        }
    }
}
