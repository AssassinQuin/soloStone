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
		private static void Define_EX1_165t1(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [EX1_165t1] Druid of the Claw (*) - COST:5 [ATK:4/HP:4]
			// - Race: beast, Set: expert1, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Charge</b>
			// --------------------------------------------------------
			// GameTag:
			// - CHARGE = 1
			// --------------------------------------------------------
			cards.Add("EX1_165t1", new CardDef() { Configure = card => {
                card.Text = "<b>Rush</b>";
                card.RefTags.Clear();
                card.SetPrintedStats(7, 6);
                card.SetPrintedCost(6);
                card.SetPrintedCharge(false);
                card.Rush = true;
                card.Tags[(GameTag)791] = 1;
                card.Tags[(GameTag)1584] = 1;
            } });
		}
	}
}
