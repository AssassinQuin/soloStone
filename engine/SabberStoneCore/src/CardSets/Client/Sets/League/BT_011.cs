using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 正义圣契（BT_011，dbf 56394）：5 费圣骑士普通法术，神圣学派，圣契牌族。卡表文本「装备一把1/4的武器。
    /// 将所有敌方随从的生命值变为1。」
    /// 规则出处（Hearthstone Wiki 的 Libram of Justice 页，2026-12-19 下载原页读过）：卡面「Equip a 1/4 weapon.
    /// Change the Health of all enemy minions to 1.」；补丁记录最后两条「Patch 20.0.0.77662 (2021-03-25): Spell
    /// school is now Holy (previously: no spell school).」「Patch 17.0.2.45932 (2020-04-20): Now costs 5 (Down from
    /// 6).」——5 费是现行；页面没有备注一节，wiki 标签是范围效果（不带目标）。
    /// 两个效果按卡面先后：先装备武器（迟到的正义 BT_011t，1/4，武器的耐久在定义行的 HEALTH 里，引擎自己映射），
    /// 再把生命值变为 1 的附魔（正义制裁 BT_011e）挂到当时的全部敌方随从上——之后才上场的敌方随从不受影响
    /// （范围效果结算时在场的那批）。附魔就是平等 EX1_619e 的同一条路：SetMaxHealth(1)，受伤的随从也一样
    /// 变成 1 点满血。圣契牌族在文件里申报（FamilyRules.Declare，标签 1546，卡表行里不带），奥尔多的侍从
    /// BT_020 一线的减费光环管得到它。
    /// </summary>
    internal static class LibramOfJustice
    {
        internal const int DbfId = 56394;

        [LeagueCard("BT_011", DbfId, Version = "d1dd32e8bf09")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Libram);     // 圣契：标签 1546，卡表的行里不带，在这里申报（E21）
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new WeaponTask("BT_011t"),
                    new AddEnchantmentTask("BT_011e", EntityType.OP_MINIONS))
            };
        }

        // 迟到的正义（BT_011t，dbf 57738）：1 费 1/4 的武器（耐久在定义行 HEALTH=4 里），白板，没有行为。
        [LeagueCard("BT_011t", 57738, Version = "ac6f232bd107")]
        internal static void ConfigureWeapon(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // 正义制裁（BT_011e，dbf 56405）：卡表文本「生命值变为1。」正义圣契的附魔，照平等 EX1_619e 的写法。
        [LeagueCard("BT_011e", 56405, Version = "1b876048816a")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) };
        }
    }
}
