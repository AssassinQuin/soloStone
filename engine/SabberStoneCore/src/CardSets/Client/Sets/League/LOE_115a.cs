using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CoreRavenIdol
    {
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
    }
}

namespace SabberStoneCore.CardSets
{
	#region copyright
	// SabberStone, Hearthstone Simulator in C# .NET Core
	// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
	//
	// SabberStone is free software: you can redistribute it and/or modify
	// it under the terms of the GNU Affero General Public License as
	// published by the Free Software Foundation, either version 3 of the
	// License.
	// SabberStone is distributed in the hope that it will be useful,
	// but WITHOUT ANY WARRANTY; without even the implied warranty of
	// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	// GNU Affero General Public License for more details.
	#endregion
	using System.Collections.Generic;
	using System.Linq;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Model;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using SabberStoneCore.src.Loader;

	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class LoeCardsGen
	{
		private static void Define_LOE_115a(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [LOE_115a] Break Free (*) - COST:1
			// - Set: loe,
			// --------------------------------------------------------
			// Text: <b>Discover</b> a minion.
			// --------------------------------------------------------
			// GameTag:
			// - DISCOVER = 1
			// - USE_DISCOVER_VISUALS = 1
			// --------------------------------------------------------
			cards.Add("LOE_115a", new CardDef(new Power
			{
				PowerTask = new DiscoverTask(DiscoverType.MINION),
			}));
		}
	}
}
