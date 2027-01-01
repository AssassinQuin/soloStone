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
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

namespace SabberStoneCore.CardSets
{
	public partial class BrmCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_BRM_027h(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_BRM_027p(cards);

			Define_BRM_027pH(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_BRM_009(cards);

			Define_BRM_010(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BRM_010t(cards);

			Define_BRM_010t2(cards);

			Define_OG_044b(cards);

			Define_BRM_010a(cards);

			Define_BRM_010b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_BRM_014(cards);

			Define_BRM_013(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BRM_014e(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_BRM_002(cards);

			Define_BRM_003(cards);

		}

		//private static void MageNonCollect(IDictionary<string, CardDef> cards)
		//{

		//}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_BRM_018(cards);

			Define_BRM_001(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BRM_018e(cards);
		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_BRM_004(cards);

			Define_BRM_017(cards);

		}

		//private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		//{
		//}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_BRM_008(cards);

			Define_BRM_007(cards);
		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_BRM_012(cards);

			Define_BRM_011(cards);

		}

		//private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		//{

		//}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_BRM_006(cards);

			Define_BRM_005(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BRM_006t(cards);
		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_BRM_016(cards);

			Define_BRM_015(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_BRM_019(cards);

			Define_BRM_020(cards);

			Define_BRM_022(cards);

			Define_BRM_024(cards);

			Define_BRM_025(cards);

			Define_BRM_026(cards);

			Define_BRM_027(cards);

			Define_BRM_028(cards);

			Define_BRM_029(cards);

			Define_BRM_030(cards);

			Define_BRM_031(cards);

			Define_BRM_033(cards);

			Define_BRM_034(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BRM_004e(cards);

			Define_BRM_012e(cards);

			Define_BRM_020e(cards);

			Define_BRM_024e(cards);

			Define_BRM_028e(cards);

			Define_BRM_033e(cards);

			Define_BRM_004t(cards);

			Define_BRM_022t(cards);

			Define_BRM_030t(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Heroes(cards);
			HeroPowers(cards);
			Druid(cards);
			DruidNonCollect(cards);
			Hunter(cards);
			HunterNonCollect(cards);
			Mage(cards);
			//MageNonCollect(cards);
			Paladin(cards);
			PaladinNonCollect(cards);
			Priest(cards);
			//PriestNonCollect(cards);
			Rogue(cards);
			Shaman(cards);
			//ShamanNonCollect(cards);
			Warlock(cards);
			WarlockNonCollect(cards);
			Warrior(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
