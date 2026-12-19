using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 基利，艾露恩之眷（DMF_733，dbf 61605）：3 费 2/2 的德鲁伊传说随从，卡表文本「战吼：将一张日蚀和一张月蚀置入你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Kiri, Chosen of Elune 页，2026-12-19 下载原页读过）：卡面「Battlecry: Add a Solar Eclipse
    /// and Lunar Eclipse to your hand.」；页面的备注一节只有生成牌列表（Solar Eclipse、Lunar Eclipse），没有别的裁定。
    /// 补丁记录读到最后一条是 Patch 26.0.4.173781（2023-04-27）费用从 4 降到 3，按这一版建（卡表的费用就是 3）。
    /// 战吼把两张写死的牌加进手牌：日蚀（DMF_058，引擎文件 Sets/League/SolarEclipse.cs）和月蚀（DMF_057，本批的另一张），
    /// 各一张，走引擎的 AddCardTo（进手前按写死的牌设来路 Fixed，满手时照引擎惯例烧牌）。
    /// </summary>
    internal static class KiriChosenOfElune
    {
        [LeagueCard("DMF_733", 61605, Version = "bc0a49e3dca4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new AddCardTo("DMF_058", EntityType.HAND),
                    new AddCardTo("DMF_057", EntityType.HAND))
            };
        }
    }
}
