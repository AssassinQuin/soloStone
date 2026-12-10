using SabberStoneCore.Actions;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 埃辛诺斯壁垒（BT_781）：「每当你的英雄即将受到伤害，改为埃辛诺斯壁垒失去 1 点耐久度。」
    /// 用引擎现成的规则机制：武器上带上 CombatRules.ReplaceHeroDamage（上游 CORE_BT_781 的同一个写法），
    /// 英雄每次将受到伤害时由 Character.TakeDamage 调 CombatRules.ReplaceDamage 拦下这一下，武器掉 1 点耐久度。
    /// 一次伤害只换 1 点耐久，不论伤害多少；武器没有耐久了（或者被沉默）就照常受伤。
    /// </summary>
    internal static class BulwarkOfAzzinoth
    {
        internal const int DbfId = 57721;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Tags[CombatRules.ReplaceHeroDamage] = 1;
        }
    }
}
