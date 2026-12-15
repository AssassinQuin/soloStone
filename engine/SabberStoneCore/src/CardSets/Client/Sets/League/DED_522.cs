using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 厨师曲奇（DED_522，dbf 65700）：3 费 2/3 的萨满鱼人。「吸血，亡语：装备一把2/3并具有吸血的搅汤棒。」
    /// 规则出处（Hearthstone Wiki 的 Cookie the Cook 页，2026-12-15 下载原页读过）：卡面「Lifesteal Deathrattle:
    /// Equip a 2/3 Stirring Rod with Lifesteal.」；补丁记录只有两次——21.6.0（2021-11-02）加入、25.0.0（2022-11-29）
    /// 改种族，行为没变过；页面没有备注一节。吸血（685）、亡语（114）都在定义标签里，不在这里点亮。
    /// 亡语装备武器走 WeaponTask（蟹甲托阿 TSC_937 的亡语同一条路）；武器装上即触发激活、离场即移除（Hero.AddWeapon /
    /// Zone.Remove 的规矩）。武器衍生物在下面。
    /// </summary>
    internal static class CookieTheCook
    {
        internal const int DbfId = 65700;

        [LeagueCard("DED_522", DbfId, Version = "51e5e0a1de61")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { DeathrattleTask = new WeaponTask("DED_522t") };
        }

        // 曲奇的搅汤棒（DED_522t，dbf 66679）：「吸血」白板武器。2 攻、3 耐久（武器的耐久在卡表 health 里，加载时
        // CardLoader 补成 DURABILITY 标签）和吸血都在定义标签里，没有行为；不进任何随机池。
        [LeagueCard("DED_522t", 66679, Version = "31408a0b5464")]
        internal static void ConfigureRod(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
