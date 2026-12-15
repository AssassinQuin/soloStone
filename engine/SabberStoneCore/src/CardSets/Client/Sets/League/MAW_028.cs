using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 渊誓者法警（MAW_028，dbf 79771）：5 费 4/4 的战士普通随从，嘲讽。卡表文本「嘲讽。战吼：如果你的护甲值大于或
    /// 等于4点，获得+4/+4。」
    /// 规则出处（Hearthstone Wiki 的 Mawsworn Bailiff 页，2026-12-15 下载原页读过）：卡面「Taunt. Battlecry: If you
    /// have 4 or more Armor, gain +4/+4.」；补丁记录只有一行「Patch 24.4.0.150659 (2022-09-27): Added.」，此后没有
    /// 改动；页面没有备注一节。嘲讽和战吼的标签都在定义行里（190、218），卡自己不用写。
    /// 护甲在战吼结算的时刻读英雄现值（Hero.Armor），够 4 点就把 +4/+4 的两个类型化效果（Effects.Attack_N/Health_N，
    /// 不写裸 Effect）直接落在自己身上（ApplyEffectTask，十字军光环 CrusaderAura 的同款写法）；不够就什么都不发生。
    /// 卡表里没有这张卡的附魔行（MAW_028e 不存在），所以增益不走附魔卡。
    /// </summary>
    internal static class MawswornBailiff
    {
        internal const int DbfId = 79771;

        [LeagueCard("MAW_028", DbfId, Version = "e7196c92b674")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = ComplexTask.Conditional(
                new SelfCondition(p => p.Controller.Hero.Armor >= 4),
                new ApplyEffectTask(EntityType.SOURCE, Effects.Attack_N(4), Effects.Health_N(4))) };
        }
    }
}
