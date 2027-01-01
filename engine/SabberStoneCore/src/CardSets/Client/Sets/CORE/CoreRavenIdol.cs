using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class CoreRavenIdol
    {
        [LeagueCard("Core_LOE_115", 113109, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ChooseOneOptions = new[] { "LOE_115a", "LOE_115b" };
            card.PrivateChooseOneOffer = true;
        }
        [LeagueCard("LOE_115a", 38112, StandardModule = true, UsesLegacy = true)]
        internal static void ConfigureMinion(Card card)
        {
            card.Implemented = true;
            var legacy = card.Power;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (s.Card.Id == "Core_LOE_115") CoreIdentityPools.Discover(g, c, s, 113109, CoreIdentityPools.Minion());
                else legacy.PowerTask.Process(g, c, s, t, stack);
            }) };
        }
        [LeagueCard("LOE_115b", 38113, StandardModule = true, UsesLegacy = true)]
        internal static void ConfigureSpell(Card card)
        {
            card.Implemented = true;
            var legacy = card.Power;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (s.Card.Id == "Core_LOE_115") CoreIdentityPools.Discover(g, c, s, 113109, CoreIdentityPools.Spell());
                else legacy.PowerTask.Process(g, c, s, t, stack);
            }) };
        }
    }
}
