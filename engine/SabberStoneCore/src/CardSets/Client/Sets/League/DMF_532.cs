// 马戏团融合怪（DMF_532）：4/5 嘲讽，「拥有全部随从类型」的融合怪。
using SabberStoneCore.Enchants;
// 挂钩点：纯关键字卡——嘲讽与全部类型都在卡表行（TAUNT/CARDRACE=ALL），Card.IsRace 原生认 ALL，无需任务树。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 马戏团融合怪（DMF_532，dbf 61428）：4 费 4/5 的中立普通随从。
    /// 卡面文本「嘲讽 本随从拥有全部随从类型。」
    /// 页面机制口径（Hearthstone Wiki 对应卡页已读，无 Rulings 节，机制标签 Amalgam/Taunt）：「全部随从类型」
    /// 是卡表行里的 CARDRACE=ALL，引擎的 Card.IsRace 原生把 ALL 当万金类型（野兽/龙/恶魔/鱼人/机械/海盗/
    /// 图腾/元素/亡灵都算），嘲讽来自行内 TAUNT 标签——所以卡文件只需 Implemented + 空 Power，不加任务树。
    /// 卡面文本以卡表行（enUS）为准。
    /// </summary>
    internal static class CircusAmalgam
    {
        [LeagueCard("DMF_532", 61428, Version = "9ac4cf6bf0ed")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
        }
    }
}
