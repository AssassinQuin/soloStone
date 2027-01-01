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
	public partial class HofCardsGen
	{
		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_GIL_130(cards);

			Define_EX1_161(cards);

		}
		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_GIL_838(cards);

			Define_CS2_031(cards);

			Define_EX1_295(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_295o(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_EX1_349(cards);
		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_GIL_837(cards);
			Define_DS1_233(cards);
		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_EX1_128(cards);

			Define_NEW1_004(cards);
		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_128e(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_GIL_530(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_EX1_310(cards);
			Define_EX1_316(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_316e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_EX1_016(cards);

			Define_EX1_050(cards);

			Define_EX1_062(cards);

			Define_EX1_112(cards);

			Define_EX1_284(cards);

			Define_EX1_298(cards);

			Define_EX1_620(cards);
			Define_GIL_692(cards);


			Define_GIL_826(cards);


			Define_NEW1_016(cards);

			Define_PRO_001(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_507e(cards);


			Define_Mekka3e(cards);

			Define_Mekka4e(cards);

			Define_NEW1_027e(cards);


			Define_Mekka1(cards);

			Define_Mekka2(cards);

			Define_Mekka3(cards);

			Define_Mekka4(cards);

			Define_Mekka4t(cards);

			Define_PRO_001at(cards);

			Define_PRO_001a(cards);

			Define_PRO_001b(cards);

			Define_PRO_001c(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Druid(cards);
			Mage(cards);
			MageNonCollect(cards);
			Paladin(cards);
			Priest(cards);
			Rogue(cards);
			RogueNonCollect(cards);
			Shaman(cards);
			Warlock(cards);
			WarlockNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
