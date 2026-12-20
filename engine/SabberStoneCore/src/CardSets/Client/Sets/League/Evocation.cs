using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 唤醒（BT_006，dbf 56389）：1 费法术。「用随机法师法术牌填满你的手牌。这些牌为临时牌。」
    /// 随机法师法术照 RandomCardTask 的牌池（只取有行为的），逐张进手牌直到手牌满，
    /// 每张进手牌后经 TemporaryRules.Make 标成临时牌（回合结束时弃掉）。牌池为空就停手。
    /// </summary>
    internal static class Evocation
    {
        internal const int DbfId = 56389;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5169d9637805）。
        [LeagueCard("BT_006", 56389, Version = "5169d9637805")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                var pool = RandomCardTask.GetCardList(s, CardType.SPELL, CardClass.MAGE)
                    .Where(spell => spell.Implemented).ToList();
                while (!c.HandZone.IsFull && pool.Count > 0)
                {
                    var spell = Entity.FromCard(c, pool[g.Random.Next(pool.Count)]);
                    // 先标临时再进手牌，和别的临时牌（玛法里奥的礼物、血瓣生物园等）同一个次序：进手牌途中手牌满了，
                    // 这张牌被烧掉，事后就不能再给它标临时（2026-12-11 冒烟局种子 29 抛过
                    // “Temporary requires a hand card or an ungranted card”）。
                    TemporaryRules.Make(spell);
                    Generic.AddHandPhase(c, spell);
                }
            }) };
        }
    }
}
