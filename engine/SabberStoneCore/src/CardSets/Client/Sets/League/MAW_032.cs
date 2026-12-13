using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 无语的证人（MAW_032，dbf 79779）：3 费 2/5 中立史诗随从（亡灵）。卡表文本「<b>奥秘</b>不会被揭示。」
    /// 规则出处（Hearthstone Wiki 的 Tight-Lipped Witness 页，2026-12-13 下载原页读过；页面没有 Notes，它注的那条
    /// 推文只是风味，没有规则）：卡面「Secrets can't be revealed.」，机制标签 AURA（持续的，随从在场就有效），行里
    /// 的 SECRET 是引用标签（它说的是别人的奥秘）。它怎么生效见 <see cref="SabberStoneCore.Actions.SecretRevealRules"/>
    /// （触发事件派发处和反制判定处的全局闸门）：场上有一张声明了它的随从时，任何一方的奥秘都不激活、不翻开，
    /// 奥秘留在秘密区里；随从离场恢复。
    /// </summary>
    internal static class TightLippedWitness
    {
        [LeagueCard("MAW_032", 79779, Version = "a14ba973490d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SecretsCantBeRevealed = true;
        }
    }
}
