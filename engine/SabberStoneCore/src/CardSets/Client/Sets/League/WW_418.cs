using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 食人魔帮歹徒（WW_418，dbf 101549）：3 费 4/4 中立普通随从。卡表文本「突袭。50%几率攻击错误的敌人。」
    /// 规则出处（Hearthstone Wiki 的 Forgetful 页，2026-12-25 读过原页）：「On most forgetful cards, the following
    /// wording is used: 50% chance to attack the wrong enemy」——本卡文本就是这个口径，卡表也带 FORGETFUL
    /// （tag 389）=1。触发用引擎现成的 ForgetfulRules.Trigger（莫戈尔的冠军 AT_088 同一条路）：攻击宣言后
    /// 50% 改打随机一个别的敌方角色（英雄和随从都算，隐身、免疫的也在内），没有别的敌人可改就不改。
    /// </summary>
    internal static class OgreGangOutlaw
    {
        [LeagueCard("WW_418", 101549, Version = "5e7052714ceb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = ForgetfulRules.Trigger() };
        }
    }
}
