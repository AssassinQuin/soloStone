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

namespace SabberStoneCore.CardSets
{
	public partial class TgtCardsGen
	{
		private static void Define_AT_051(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [AT_051] Elemental Destruction - COST:3
			// - Set: tgt, Rarity: epic
			// --------------------------------------------------------
			// Text: Deal $4-$5 damage to all minions. <b>Overload:</b> (5) @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - OVERLOAD = 5
			// - OVERLOAD_OWED = 5
			// --------------------------------------------------------
			cards.Add("AT_051", new CardDef(new Power
			{
				PowerTask = new DamageTask(4, 1, EntityType.ALLMINIONS, true)
			}) { Configure = card => {
                card.Text = "Deal $4-$5 damage to all minions. <b>Overload:</b> (2)";
                card.RefTags.Clear();
                card.Tags[(GameTag)215] = 1;
                card.Overload = 2;
            } });
		}
	}
}
