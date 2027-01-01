using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class WelcomeHome
    {
        [LeagueCard("TIME_EVENT_997e", 123417, StandardModule = true)]
        internal static void Enchantment(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask((g,c,s,t,stack) => {
                if (c.BoardZone.IsFull) return;
                var picked = OfflineCardPools.Pick(g, Pool(), c.HeroClass, 123416, PoolDestination.Summon);
                if (picked == null) return;
                var dead = (s as Model.Entities.Enchantment)?.Target as BoardObject ?? s as BoardObject;
                // Minions that died in the same batch may already have shrunk the board below the location's last slot.
                int position = System.Math.Min(dead?.LastBoardPosition ?? c.BoardZone.SlotCount, c.BoardZone.SlotCount);
                var minion = (Minion)Entity.FromCard(c, picked, new EntityData {
                    [GameTag.CREATOR] = s.Id, [GameTag.DISPLAYED_CREATOR] = s.Id, [GameTag.PREMIUM] = (t as Model.Entities.Enchantment)?[GameTag.PREMIUM] ?? s[GameTag.PREMIUM] });
                Generic.SummonBlock(g,minion,position,s);
            }) };
        }
    }
}
