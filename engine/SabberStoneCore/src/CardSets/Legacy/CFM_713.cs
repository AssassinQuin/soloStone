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
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GangsCardsGen
	{
		private static void Define_CFM_713(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [CFM_713] Jade Blossom - COST:3
			// - Set: gangs, Rarity: common
			// --------------------------------------------------------
			// Text: Summon a{1} {0} <b>Jade Golem</b>. Gain an empty Mana Crystal.@Summon a <b>Jade Golem</b>. Gain an empty Mana Crystal.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_MINION_SLOT_OR_MANA_CRYSTAL_SLOT = 0
			// --------------------------------------------------------
			// RefTag:
			// - JADE_GOLEM = 1
			// --------------------------------------------------------
			cards.Add("CFM_713", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_MINION_SLOT_OR_MANA_CRYSTAL_SLOT,0}}, new Power
			{
				PowerTask = ComplexTask.Create(
					ComplexTask.SummonJadeGolem(SummonSide.SPELL),
					new ManaCrystalEmptyTask(1))
			}));
		}
	}
}
