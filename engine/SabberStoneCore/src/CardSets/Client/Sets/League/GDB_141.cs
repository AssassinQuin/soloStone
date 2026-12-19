using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 伊瑞尔，希望信标（GDB_141，dbf 111653）：3 费 3/3 的圣骑士传说德莱尼随从，突袭随卡表，卡表文本
    /// 「亡语：从一条更古老的时间线里获取三张不同的圣契！」
    /// 规则出处（Hearthstone Wiki 的 Yrel, Beacon of Hope 页，2026-12-19 下载原页读过）：卡面「Rush. Deathrattle: Get three
    /// different Librams from an older timeline!」；页面的备注一节裁定「不是从全部圣契里随机」——它总是恰好生成
    /// 三张特定的圣契：智慧圣契（Libram of Wisdom）、公正圣契（Libram of Justice）、希望圣契（Libram of Hope）
    /// （都是外域的灰烬那几版），永远不会生成审判圣契（Libram of Judgment，狂乱的暗月马戏团那版）。三张保证互不相同
    /// （各一张）。补丁记录读到最后一条是 Patch 34.6.0.235290（2026-02-09）费用降到 3（31.0.3 曾从 5 降到 4、
    /// 攻击从 4 降到 3），按这一版建（卡表就是 3 费 3/3）。
    /// 亡语把三张写死的牌各一张加进手牌：智慧圣契 BT_025、公正圣契 BT_011、希望圣契 BT_024（三张都有自己的行为文件，
    /// BT_011/BT_024 是本批的并行组写的）。三张互不相同是写死的列表保证的；满手时照引擎惯例烧牌。
    /// 突袭在定义标签里（卡表 mechanics 的 RUSH），亡语标签也是。
    /// </summary>
    internal static class YrelBeaconOfHope
    {
        [LeagueCard("GDB_141", 111653, Version = "0fc82f70afd4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Create(
                    new AddCardTo("BT_025", EntityType.HAND),
                    new AddCardTo("BT_011", EntityType.HAND),
                    new AddCardTo("BT_024", EntityType.HAND))
            };
        }
    }
}
