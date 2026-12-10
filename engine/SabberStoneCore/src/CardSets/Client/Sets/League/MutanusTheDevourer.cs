using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 吞噬者穆坦努斯（WC_030）：「战吼：吃掉你对手手牌中的一张随从牌，获得其属性值。」
    /// 随机吃一张（当前攻血，官方补丁说明按现在的数值算），给自己挂按脚本数值的 +X/+X 附魔
    /// （WC_030e「被吞噬」）。被吃的那张离开对局：出手牌走手牌离开的正路，Reset 后进搁置区、
    /// ZONE=REMOVEDFROMGAME——不进墓地，不是死亡也不是弃牌，它的亡语和弃牌触发都不发。
    /// 「吃掉」的去向官方没有说明，这是假设；引擎现成的「彻底离场」只有战场专用的
    /// RemoveMinionFromGame，手牌这一侧照它的写法搬过来。
    /// </summary>
    internal static class MutanusTheDevourer
    {
        internal const int DbfId = 63398;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(Eat) };
        }

        private static void Eat(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var pool = controller.Opponent.HandZone.OfType<Minion>().ToArray();
            if (pool.Length == 0 || !(source is Minion mutanus)) return;
            var eaten = pool[game.Random.Next(pool.Length)];
            game.OnRandomHappened(true);
            Generic.AddEnchantmentBlock(game, Cards.FromId("WC_030e"), mutanus, mutanus,
                eaten.AttackDamage, eaten.Health);
            var owner = eaten.Controller;
            owner.HandZone.Remove(eaten);
            eaten.Reset();
            if (game.History)
            {
                eaten[GameTag.ZONE_POSITION] = 0;
                game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(eaten.Id, Zone.REMOVEDFROMGAME));
            }
            owner.SetasideZone.AddWithoutZoneTag(eaten);
            eaten[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
        }

        // 被吞噬（WC_030e）：按脚本数值加攻血（附魔的数值是战吼当时抄下来的攻血）。
        internal static void ConfigureStats(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(0), Effects.Health_N(0)) { UseScriptTag = true } };
        }
    }
}
