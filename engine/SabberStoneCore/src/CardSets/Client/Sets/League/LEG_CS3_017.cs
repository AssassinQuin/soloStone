using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 甘尔葛战刃铸造师（LEG_CS3_017，dbf 130584）：3 费 3/3 恶魔（恶魔猎手普通随从）。卡表文本
    /// 「流放：在本回合中，使你的英雄获得+3攻击力。」流放成立与否是引擎自己的判定
    /// （OutcastRules.PlayedFromEdge：打出时 PlayCard.Capture 记下手牌两端，吞噬魔法 BT_490 同一条路）。
    /// 「本回合 +3 攻击」挂在英雄上走恶魔猎手起手技能自带的 +1 攻击附魔 HERO_10bpe（自带定义、已在注册表，
    /// Enchant(Effects.Attack_N(1))、IsOneTurnEffect 回合结束清）：叠三份，英雄技能升级版 HERO_10bp2 叠两份
    /// 给 +2 是同一条引擎路径。真实对局是一张 +3 附魔（源表里没有引擎行的衍生牌）；三份同语义附魔数值、
    /// 到期一致，按近似上报。
    /// </summary>
    internal static class GanargGlaivesmith
    {
        [LeagueCard("LEG_CS3_017", 130584, Version = "6bd1066796ed")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    if (!OutcastRules.PlayedFromEdge((IPlayable)s)) return;
                    for (int i = 0; i < 3; i++)
                        new AddEnchantmentTask("HERO_10bpe", EntityType.HERO).Process(g, c, s, t, k);
                })
            };
        }
    }
}
