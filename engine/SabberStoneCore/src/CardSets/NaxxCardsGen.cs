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
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

namespace SabberStoneCore.CardSets
{
	public partial class NaxxCardsGen
	{
		private static void Druid(Dictionary<string, CardDef> cards)
		{
			Define_FP1_019(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_FP1_019t(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_FP1_011(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_FP1_018(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_FP1_020(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_FP1_020e(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_FP1_023(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_FP1_023e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_FP1_026(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_FP1_025(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_FP1_022(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_FP1_021(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_FP1_001(cards);

			Define_FP1_002(cards);

			Define_FP1_003(cards);

			Define_FP1_004(cards);

			Define_FP1_005(cards);

			Define_FP1_007(cards);

			Define_FP1_008(cards);

			Define_FP1_009(cards);

			Define_FP1_010(cards);

			Define_FP1_012(cards);

			Define_FP1_013(cards);

			Define_FP1_014(cards);

			Define_FP1_015(cards);

			Define_FP1_016(cards);

			Define_FP1_017(cards);

			Define_FP1_024(cards);

			Define_FP1_027(cards);

			Define_FP1_028(cards);

			Define_FP1_029(cards);

			Define_FP1_030(cards);

			Define_FP1_031(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_FP1_005e(cards);

			Define_FP1_028e(cards);

			Define_FP1_030e(cards);

			Define_FP1_002t(cards);

			Define_FP1_006(cards);

			Define_FP1_007t(cards);

			Define_FP1_012t(cards);

			Define_FP1_014t(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Druid(cards);
			DruidNonCollect(cards);
			Hunter(cards);
			Mage(cards);
			Paladin(cards);
			PaladinNonCollect(cards);
			Priest(cards);
			PriestNonCollect(cards);
			Rogue(cards);
			Shaman(cards);
			Warlock(cards);
			Warrior(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
