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

namespace SabberStoneCore.CardSets.Standard
{
	public partial class Expert1CardsGen
	{
		private static void Define_EX1_573b(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DRUID
			// [EX1_573b] Shan'do's Lesson (*) - COST:0
			// - Fac: neutral, Set: expert1,
			// --------------------------------------------------------
			// Text: Summon two 2/2 Treants with <b>Taunt</b>.
			// --------------------------------------------------------
			cards.Add("EX1_573b", new CardDef(new Power
			{
				PowerTask = new EnqueueTask(2, new SummonTask("EX1_573t", SummonSide.SPELL))
			}) { Configure = card => {
                card.Text = "Summon two 2/2 Treants with <b>Taunt</b>.";
                card.RefTags.Clear();
                card.RefTags[(GameTag)190] = 1;
                card.SetPrintedCost(8);
            } });
		}
	}
}
