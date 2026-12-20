using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 飞翼焊装（TTN_463）：「弃掉你费用最高的牌。对所有随从造成等同于其费用的伤害。」
    /// 费用最高的牌有多张时随机弃一张，费用取当前费用。弃牌会触发抽牌（炉底燃料、古尔丹之手），手牌随之变化，
    /// 所以先记下这张牌和它的费用；弃牌触发的效果结算完，再造成伤害。手里没有别的牌时费用是 0，不造成伤害。
    /// </summary>
    internal static class WingWelding
    {
        internal const int DbfId = 97619;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7aec426aaee5）。
        [LeagueCard("TTN_463", 97619, Version = "7aec426aaee5")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = ComplexTask.Create(
                    new CustomTask((g, c, s, t, stack) => {
                        // 法术打出时已经离开手牌，手牌里就是要比较的牌。
                        IPlayable[] hand = c.HandZone.ToArray();
                        stack.Playables = new List<IPlayable>();
                        if (hand.Length == 0) { stack.Number = 0; return; }
                        int cost = hand.Max(p => p.Cost);
                        IPlayable[] highest = hand.Where(p => p.Cost == cost).ToArray();
                        stack.Number = cost;
                        stack.Playables.Add(highest[highest.Length == 1 ? 0 : g.Random.Next(highest.Length)]);
                        if (highest.Length > 1) g.OnRandomHappened(true);
                    }),
                    new DiscardTask(EntityType.STACK),
                    new CustomTask((g, c, s, t, stack) => {
                        if (stack.Number > 0)
                            new DamageNumberTask(EntityType.ALLMINIONS).Process(g, c, s, t, stack);
                    }))
            };
        }
    }
}
