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
    internal static partial class BlackrockNRoll
    {

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 4bf4e4645b9a）。
        [LeagueCard("ETC_417", 90678, Version = "483b19d1e87c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                foreach (var minion in c.DeckZone.Where(p => p.Card.Type == CardType.MINION).ToArray())
                {
                    int cost = minion.Card.Cost;
                    minion[GameTag.ATK] += cost;
                    minion[GameTag.HEALTH] += cost;
                    Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, minion);
                }
            }) };
        }
    }
}
