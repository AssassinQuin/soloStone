using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EonarTheLifeBinder
    {

        // 自行生长（TTN_903t，dbf 96707）：「抽牌，直到你的手牌已满。」引擎自己的抽牌路径一张一张抽，
        // 手牌满或牌库空就停（Bag of Stuffing 的写法）；抽满被烧掉的照抽牌路径自己的规矩。
        // 抽牌保险丝（净进展判）：一次抽既没让手牌变多、也没让牌库变少，就是「抽到即施放、施放又洗回牌库」
        // 的回灌形态（翡翠 idols 族）——两个停止条件永远不成立，无界循环把一次模拟挂满一局（采样实证：CPU 满转、
        // 内存涨到 9.3GB）。有进展（手牌向满走、或牌库向空走）就照常继续，
        // 真实对局里带着合法回灌抽牌的走向不变（回放记录对账）。
        [LeagueCard("TTN_903t", 96707, Version = "140a1927727c")]
        internal static void ConfigureGrowth(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int lastHand = -1, lastDeck = -1;
                while (!c.HandZone.IsFull && !c.DeckZone.IsEmpty)
                {
                    if (c.HandZone.Count <= lastHand && c.DeckZone.Count >= lastDeck) break;
                    lastHand = c.HandZone.Count;
                    lastDeck = c.DeckZone.Count;
                    Generic.Draw(c);
                }
            }) };
        }
    }
}
