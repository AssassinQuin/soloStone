using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class DeathwingWorldbreaker
    {
        internal const int DbfId = 125467;
        private static readonly string[] Options = { "CATA_190t10", "CATA_190t11", "CATA_190t12", "CATA_190t13" };
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type: CardType.MINION, race: Race.DRAGON, rarity: Rarity.LEGENDARY);
        [OfflinePool("CATA_190h",DbfId)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("legendary-dragon",Filter(),new[] {
            "DEATHKNIGHT", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR", "DEMONHUNTER" }, destination: PoolDestination.Deck) };
        private static int Count(IPlayable source) => 1 << HeraldRules.Tier(source.Controller);
        internal static void Refresh(Controller controller)
        {
            var hero = controller.Hero;
            if (hero?.Card.Id == "CATA_190h")
                hero.Card.UpdateHistoryDisplays(hero);
        }
    }
}
