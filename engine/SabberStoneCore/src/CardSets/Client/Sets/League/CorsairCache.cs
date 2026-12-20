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
    /// <summary>
    /// 海盗藏品（BT_124，dbf 56512）：2 费法术。「抽一张武器牌。使其获得+1/+1。」
    /// 用引擎现成的 EffectContext.DrawWhere 从牌库里挑一张武器抽上来，没有武器就不抽（不吃疲劳）；
    /// 抽到的武器在手牌里挂附魔 BT_124e：攻击 +1、耐久 +1（武器的耐久是 DURABILITY 标签，
    /// 写法同上游加武器的耐久增益，如 GANGS 的武器附魔）。
    /// </summary>
    internal static class CorsairCache
    {
        internal const int DbfId = 56512;
        internal const int EnchantDbfId = 57943;
        internal const string EnchantId = "BT_124e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 572a4deb8e40）。
        [LeagueCard("BT_124", 56512, Version = "572a4deb8e40")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var ctx = new EffectContext(g, c.Id, s.Id, stack: stack);
                var drawn = ctx.DrawWhere(p => p.Card.Type == CardType.WEAPON);
                if (drawn != null)
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, drawn);
            }) };
        }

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
