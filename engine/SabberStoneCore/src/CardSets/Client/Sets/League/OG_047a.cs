using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CoreFeralRage
    {
        [LeagueCard("OG_047a", 38332, StandardModule = true, UsesLegacy = true)]
        internal static void Configure0(Card card) => card.Implemented = true;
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
	using SabberStoneCore.Actions;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using static SabberStoneCore.Tasks.SimpleTasks.RitualTask;
	using SabberStoneCore.src.Loader;
	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class OgCardsGen
	{
		private static void Define_OG_047a(Dictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [OG_047a] Evolve Spines (*) - COST:0
			// - Set: og,
			// --------------------------------------------------------
			// Text: Give your hero +4 Attack this turn.
			// --------------------------------------------------------
			cards.Add("OG_047a", new CardDef(new Power
			{
				PowerTask = new AddEnchantmentTask("OG_047e", EntityType.HERO)
			}));
		}
	}
}
