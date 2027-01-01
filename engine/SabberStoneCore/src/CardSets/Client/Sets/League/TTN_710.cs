// 远古图腾（TTN_710）：0 费 0/3 图腾白板随从；无行为面，声明 Implemented 即完成。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 远古图腾（TTN_710，dbf 97570）：0 费 0/3 中立普通随从，种族图腾。
    /// 卡面文本为空（卡表行 text = ""，wiki 页面无 mechanicTags/refTags）。
    /// 规则出处（Hearthstone Wiki 的 Ancient Totem 页，下载原页读过）：页面无 Rulings，唯一内容是
    /// 「Ancient Totem is a Strength Totem」的魔兽背景注（美术来源说明，不是游戏机制）；
    /// 卡表行 COLLECTIBLE=1，是可收集的普通随从，不进任何图腾召唤池（图腾池是引擎
    /// Cards.BasicTotems 的固定四张基础图腾，按卡表清单取，不按种族派生）。
    /// 读法：白板。没有战吼/亡语/触发/光环，不写 Power——与 REV_360t4 同形（只声明 Implemented）。
    /// </summary>
    internal static class AncientTotem
    {
        [LeagueCard("TTN_710", 97570, Version = "d6c02bb7b102")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 排除出 Legacy 随机池不需要写：Cards.cs 的随机池过滤已按 LeagueFacts.IsLeagueAdded 排掉新增卡
            // （ExcludeFromLegacyRandomPools 是只读计算属性，骨架模板赋值过它，CS0200）。
        }
    }
}
