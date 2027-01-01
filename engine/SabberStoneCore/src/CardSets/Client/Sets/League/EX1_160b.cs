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
    internal static partial class CorePowerOfTheWild
    {
        [LeagueCard("EX1_160b", 835, StandardModule = true, UsesLegacy = true)]
        internal static void Configure1(Card card) => card.Implemented = true;
    }
}

namespace SabberStoneCore.CardSets.Standard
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
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using SabberStoneCore.src.Loader;

	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class Expert1CardsGen
	{
		private static void Define_EX1_160b(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [EX1_160b] Leader of the Pack (*) - COST:0
			// - Fac: neutral, Set: expert1,
			// --------------------------------------------------------
			// Text: Give your minions +1/+1.
			// --------------------------------------------------------
			cards.Add("EX1_160b", new CardDef(new Power
			{
				PowerTask = new AddEnchantmentTask("EX1_160be", EntityType.MINIONS)
			}));
		}
	}
}
