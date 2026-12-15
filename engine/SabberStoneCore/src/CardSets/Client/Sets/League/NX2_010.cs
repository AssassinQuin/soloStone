using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 死亡甲虫（NX2_010，dbf 86507）：6 费 6/6 亡灵的德鲁伊普通随从，嘲讽。卡表文本「嘲讽。法力渴求（11）：获得
    /// +4/+4和冲锋。」
    /// 规则出处（Hearthstone Wiki 的 Death Beetle 页，2026-12-15 下载原页读过）：卡面「Taunt. Manathirst (11): Gain
    /// +4/+4 and Charge.」；补丁记录只有一行「Patch 25.4.0.165029 (2023-02-14): Added.」，此后没有改动；页面没有备注
    /// 一节，Trivia 只说这张卡的法力渴求（11）预示了后来能提法力上限的牌（野性之心古夫、音频放大器）。嘲讽的标签在
    /// 定义行里（190），卡自己不用写。
    /// 法力渴求在打出的时刻判（Actions/KeywordRules.Manathirst：持有的永久水晶算，临时和被锁的不算；随从只有从手里
    /// 打出才算，战吼本来只在打出时发生）：够 11 个就给自己挂附魔 NX2_010e（+4/+4 和冲锋）；不够就只是个 6/6 嘲讽。
    /// 冲锋用引擎的 Effects.Charge（SET 写进 CHARGE 标签的效果通道，和嘲讽的 SET 同一个道理）。
    /// </summary>
    internal static class DeathBeetle
    {
        internal const int DbfId = 86507;
        internal const string Enchant = "NX2_010e";

        [LeagueCard("NX2_010", DbfId, Version = "694e5e2cdd58")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Conditional(
                new SelfCondition(p => KeywordRules.Manathirst(p.Controller, 11)),
                new AddEnchantmentTask(Enchant, EntityType.SOURCE)) };
        }

        // 致命死亡（NX2_010e，dbf 93126，卡表里叫 Deathly）：死亡甲虫的附魔，+4/+4 和冲锋。
        [LeagueCard("NX2_010e", 93126, Version = "cac8a5a54268")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4), Effects.Charge) };
        }
    }
}
