using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 枪手库尔特鲁斯（WW_401，dbf 98652）：5 费 4/4。「战吼：如果你的套牌里没有相同的牌，
    /// 则对敌方手牌中的随从开六枪，每枪造成2点伤害。」
    /// 高地条件照深岩矿工布莱恩的写法：看开局那副牌表（Controller.DeckCards）有没有两张同身份的牌。
    /// 满足时开六枪：每枪随机命中敌方手牌里的一张随从（手牌里的随从是 Minion 实体，可以带伤下场）。
    /// 近似：引擎的伤害管线对手牌里的角色直接拒收（Character.TakeDamage 只结算战场上的），
    /// 所以每枪直写 DAMAGE 标记——不触发受击类触发器、不与圣盾交互；被打到 0 血的随从当场
    /// 消灭（DestroyCardBlock：进墓地、发“被销毁”触发，线上版本也是手牌里的随从枪杀即毁）。
    /// </summary>
    internal static class GunslingerKurtrus
    {
        internal const int DbfId = 98652;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e500fc6be717）。
        [LeagueCard("WW_401", 98652, Version = "e500fc6be717")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (!DeckStartedWithNoDuplicates(c)) return;
                for (int shot = 0; shot < 6; shot++)
                {
                    Minion[] hand = c.Opponent.HandZone.OfType<Minion>().ToArray();
                    if (hand.Length == 0) break;                  // 枪杀的随从当场消灭，不在手里了
                    Minion victim = hand[g.Random.Next(hand.Length)];
                    victim[GameTag.DAMAGE] = victim[GameTag.DAMAGE] + 2;
                    if (victim.Health <= 0)
                        Generic.DestroyCardBlock(victim.Controller, victim);
                }
            }) };
        }

        // 开局牌表里没有身份相同的两张：DeckbuildingRules.StartedWithNoDuplicates。
        private static bool DeckStartedWithNoDuplicates(Controller controller) => DeckbuildingRules.StartedWithNoDuplicates(controller);
    }
}
