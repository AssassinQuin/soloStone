using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 凯丽娅·邪魂（AV_267，dbf 68061）：6 费 6/6 的恶魔猎手传说随从。「战吼： 变形成为你牌库中一个恶魔的6/6复制。」
    /// 规则出处（Hearthstone Wiki 的 Caria Felsoul 页，2026-12-15 下载原页读过）：卡面如上；页面没有备注一节，
    /// 补丁记录只有加入（Alterac Valley）和一次竞技场轮换；页面标签是 Deck-related、Demon-related、Random。
    /// 卡表里凯丽娅自己没有种族标签（页面的 Race 是原画里的夜精灵）：她不是恶魔，所以「牌库中一个恶魔」永远不含她自己。
    /// 结算（照塑皮者摩尔甘 DAL_052 的形状）：牌库里随机取一只恶魔（有则随机一只，没有则战吼空过、不记随机），
    /// 变形走引擎自己的 Generic.ChangeEntityBlock；「6/6 的复制」：新实体的攻击力、生命值上限写成 6/6（不是照抄恶魔的数值，
    /// AV_113 里「3 点攻击的复制」同款写法），恶魔带的关键字（如嘲讽）照抄；费用照牌库里那只恶魔当时的费用
    /// （牌库减费跟着走），不是印的费用。变形不重跑恶魔的战吼。
    /// </summary>
    internal static class CariaFelsoul
    {
        internal const int DbfId = 68061;

        private static readonly ISimpleTask Transform = new CustomTask((g, c, s, t, k) => {
            var demons = c.DeckZone.Where(p => p.Card.Type == CardType.MINION && p.Card.IsRace(Race.DEMON)).ToArray();
            if (demons.Length == 0) return;
            var pick = demons[g.Random.Next(demons.Length)];
            g.OnRandomHappened(true);
            Generic.ChangeEntityBlock.Invoke(c, (IPlayable)s, pick.Card, false);
            if (s is Minion me)
            {
                me.AttackDamage = 6;
                me.BaseHealth = 6;
                me.Cost = pick.Cost;
            }
        });

        [LeagueCard("AV_267", DbfId, Version = "07ca5d52a94a")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = Transform };
        }
    }
}
