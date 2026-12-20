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
    /// 天灾幻术师（RLK_217）：「亡语：将你牌库中另一个亡语随从的 4/4 复制置入你的手牌，其法力值消耗减少（4）点。」
    /// 从牌库里随机取一张亡语随从（不算另一张天灾幻术师：「另一个」），在手里造一份复制（Generic.Copy，原来的那张不动），
    /// 把复制写成 4/4、费用减 4（下限 0）。牌库里没有别的亡语随从就什么都不给；手牌满了复制照常生成、进墓地。
    /// </summary>
    internal static class ScourgeIllusionist
    {
        internal const int DbfId = 84385;
        private const string OwnId = "RLK_217";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 49883d1f65b3）。
        [LeagueCard("RLK_217", 84385, Version = "49883d1f65b3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                var donors = controller.DeckZone
                    .Where(p => p.Card.Type == CardType.MINION && p.Card[GameTag.DEATHRATTLE] != 0 && p.Card.Id != OwnId)
                    .ToArray();
                if (donors.Length == 0) return;
                IPlayable copy = Generic.Copy(controller, source, donors[game.Random.Next(donors.Length)], Zone.HAND);
                Effects.SetAttack(4).ApplyTo(copy);
                Effects.SetMaxHealth(4).ApplyTo(copy);
                Effects.ReduceCost(4).ApplyTo(copy);
            }) };
        }
    }
}
