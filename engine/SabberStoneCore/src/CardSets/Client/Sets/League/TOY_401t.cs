using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 古尔丹之颅（TOY_401t，dbf 102322）：5 费法术「Draw 3 cards. &lt;b&gt;Outcast:&lt;/b&gt; Reduce their
    /// Cost by (3).」——5 费是初版，希希集初版池之一。
    /// 规则出处（Hearthstone Wiki 的 Skull of Gul'dan 页，2026-12-19 下载原页读过）：补丁记录
    /// 「Patch 17.0.0.44222 (2020-03-26): Added, at a cost of 5 mana.」「Patch 17.0.0.45310 (2020-04-09):
    /// Now costs 6 (Up from 5).」——现代印制版 BT_601 是 6 费；「their」= 抽到的三张（页面同口径）。
    /// 抽三张（DrawTask toStack，抽到的进栈）；流放成立（OutcastRules.PlayedFromEdge，希希集战吼同一条
    /// 判定）时，给抽到的、还在手里的牌各挂一次 -3 费附魔——满手牌被烧掉的不挂（PITFALLS 的「抽到的牌不
    /// 一定还在手里」）。附魔是构造的 BT_601e（零售同一张牌的费用附魔「Costs (3) less.」dbf 58605；
    /// Effects.AddCost(-3) 的 typed 效果，Hunter.cs 一线的费用附魔同一条路）：它也没有联赛行（tokens.txt
    /// 未列，三份 facts 都没有行），构造说明同 TOY_400t3.cs 的类注释；缺行卡号已按数量上报（四张）。
    /// 减费是永久的（挂上就在，打出后随实体退场）。
    /// </summary>
    internal static class SkullOfGuldan
    {
        internal const int DbfId = 102322;

        // 费用附魔的构造定义（行缺失，见类注释），在登记时建好。
        [LeagueCard("TOY_401t", DbfId, Version = "d739c9db24c1")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 抽三张进栈；外环（ PlayedFromEdge，引擎的 Outcast 判定）才给还在手里的三张挂减费附魔——
            // 队列喂 stack 的既有形状（马林/过滤法杖同一条路），不手调 Process。
            card.Power = new Power
            {
                PowerTask = ComplexTask.Create(
                    new DrawTask(true, 3),
                    ComplexTask.Conditional(
                        new SelfCondition(p => OutcastRules.PlayedFromEdge(p)),
                        new AddEnchantmentTask("BT_601e", EntityType.STACK)))
            };
        }
    }

    // 「Costs (3) less.」（BT_601e，dbf 58605，卡表行原样）：行进了 tokens.txt（2026-12-19），从构造定义转正规登记。
    internal static class SkullDiscount
    {
        [LeagueCard("BT_601e", 58605, Version = "00eb28a32191")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AddCost(-3)) };
        }
    }
}