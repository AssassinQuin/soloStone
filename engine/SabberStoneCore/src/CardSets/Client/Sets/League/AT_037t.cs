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
    internal static partial class CoreLivingRoots
    {
        [LeagueCard("AT_037t", 2790, StandardModule = true, UsesLegacy = true)]
        internal static void Configure2(Card card) => card.Implemented = true;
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

	#if NOSPAN
	using SabberStoneCore.Model.Zones;
	#else
	using System;
	#endif
	using System.Collections.Generic;
	using System.Linq;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.src.Loader;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;

	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class TgtCardsGen
	{
		private static void Define_AT_037t(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [AT_037t] Sapling (*) - COST:1 [ATK:1/HP:1]
			// - Set: tgt,
			// --------------------------------------------------------
			cards.Add("AT_037t", new CardDef());
		}
	}
}
