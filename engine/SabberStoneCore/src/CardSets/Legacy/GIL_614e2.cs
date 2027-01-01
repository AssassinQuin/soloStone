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

using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class GilneasCardsGen
	{
		private static void Define_GIL_614e2(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [GIL_614e2] Voodoo Doll Cursing (*) - COST:0
			// - Set: gilneas, Rarity: epic
			// --------------------------------------------------------
			// Text: <b>Deathrattle:</b> Destroy {0}.
			// --------------------------------------------------------
			cards.Add("GIL_614e2", new CardDef(new Power
			{
				DeathrattleTask = ComplexTask.Create(
					new CustomTask((g, c, s, t, stack) =>
						{
							if (!(g.IdEntityDic[t[GameTag.TAG_SCRIPT_DATA_NUM_1]] is Minion m))
								return;
							if (m.IsSilenced ||
								!m.NativeTags.TryGetValue(GameTag.VOODOO_LINK, out int v) ||
								v == 0 ||
								m.Zone.Type != Zone.PLAY) return;
							stack.Flag = true;
							stack.Playables = new IPlayable[] { m };
						}),
					new FlagTask(true,
					new DestroyTask(EntityType.STACK)))
			}));
		}
	}
}
