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
		private static void Define_AT_043(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [AT_043] Astral Communion - COST:5
			// - Set: tgt, Rarity: epic
			// --------------------------------------------------------
			// Text: Gain 10 Mana Crystals. Discard your hand.
			// --------------------------------------------------------
			// GameTag:
			// - 890 = 10
			// --------------------------------------------------------
			cards.Add("AT_043", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
			new DiscardTask(EntityType.HAND),
			new CustomTask((g, c, s, t, stack) =>
				{
					if (c.BaseMana >= c[GameTag.MAXRESOURCES])
					{
						stack.Flag = true;
						return;
					}

					SabberStoneCore.Actions.Generic.ChangeManaCrystal.Invoke(c, 10, true);
					c.OverloadLocked = 0;
					c.OverloadOwed = 0;
					c.TemporaryMana = 0;
				}),
			new FlagTask(true, new AddCardTo("CS2_013t", EntityType.HAND)))
			}));
		}
	}
}
