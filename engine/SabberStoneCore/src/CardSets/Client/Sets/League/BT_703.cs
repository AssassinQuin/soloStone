using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 被诅咒的流浪者（BT_703，dbf 56379）：7 费 7/5 的盗贼普通随从，卡表文本「亡语：召唤一个7/5并具有潜行的阴影。」
    /// 规则出处（Hearthstone Wiki 的 Cursed Vagrant 页，2026-12-18 下载原页读过）：卡面「Deathrattle: Summon a 7/5 Shadow
    /// with Stealth.」；补丁记录读到最后一条是 Patch 17.0.0.44222（2020-03-26）Added，之后没有改动；页面没有备注一节。
    /// 亡语在随从移出战场之后结算（Hearthstone Wiki 的 Deathrattle 页），所以满场时它腾出的位置正好放阴影：阴影落在它死掉的
    /// 位置（SummonSide.DEATHRATTLE）。本体还在场上时被触发而场已满，就不召唤：SummonTask 场满时返回 STOP，包一层条件，
    /// 不挡后面的任务（火圈鬼母 DMF_533 同一条路）。潜行在定义标签里（191），攻击后由引擎解除。
    /// </summary>
    internal static class CursedVagrant
    {
        internal const int DbfId = 56379;

        [LeagueCard("BT_703", DbfId, Version = "97acfe5722de")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask("BT_703t", SummonSide.DEATHRATTLE))
            };
        }

        // 被诅咒的阴影（BT_703t，dbf 57498）：7 费 7/5 的亡灵随从，潜行在定义标签里，白板，没有行为。
        [LeagueCard("BT_703t", 57498, Version = "dc271f6d1c1b")]
        internal static void ConfigureCursedShadow(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
