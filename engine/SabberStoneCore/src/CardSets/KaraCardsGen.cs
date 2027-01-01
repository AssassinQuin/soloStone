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
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class KaraCardsGen
	{
		private static void Druid(Dictionary<string, CardDef> cards)
		{
			Define_KAR_065(cards);

			Define_KAR_300(cards);

			Define_KAR_075(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_KAR_005(cards);

			Define_KAR_006(cards);

			Define_KAR_004(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_KAR_004a(cards);

			Define_KAR_005a(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_KAR_009(cards);

			Define_KAR_092(cards);

			Define_KAR_076(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_KAR_010(cards);

			Define_KAR_057(cards);

			Define_KAR_077(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_KAR_010a(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_KAR_035(cards);

			Define_KAR_204(cards);

			Define_KAR_013(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_KAR_069(cards);

			Define_KAR_070(cards);

			Define_KAR_094(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_KAR_094a(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_KAR_021(cards);

			Define_KAR_073(cards);

			Define_KAR_063(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_KAR_089(cards);

			Define_KAR_205(cards);

			Define_KAR_025(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_KAR_025a(cards);

			Define_KAR_025b(cards);

			Define_KAR_025c(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_KAR_026(cards);

			Define_KAR_091(cards);

			Define_KAR_028(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_KAR_026t(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_KAR_011(cards);

			Define_KAR_029(cards);

			Define_KAR_030a(cards);

			Define_KAR_033(cards);

			Define_KAR_036(cards);

			Define_KAR_037(cards);

			Define_KAR_041(cards);

			Define_KAR_044(cards);

			Define_KAR_061(cards);

			Define_KAR_062(cards);

			Define_KAR_095(cards);

			Define_KAR_096(cards);

			Define_KAR_097(cards);

			Define_KAR_114(cards);

			Define_KAR_702(cards);

			Define_KAR_710(cards);

			Define_KAR_711(cards);

			Define_KAR_712(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_KAR_036e(cards);

			Define_KAR_037t(cards);

			Define_KAR_041e(cards);

			Define_KAR_077e(cards);

			Define_KAR_095e(cards);

			Define_KAR_114e(cards);

			Define_KAR_702e(cards);

			Define_KAR_030(cards);

			Define_KAR_044a(cards);

			Define_KAR_710m(cards);

			Define_KAR_097t(cards);
		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Druid(cards);
			Hunter(cards);
			HunterNonCollect(cards);
			Mage(cards);
			Paladin(cards);
			PaladinNonCollect(cards);
			Priest(cards);
			Rogue(cards);
			RogueNonCollect(cards);
			Shaman(cards);
			Warlock(cards);
			WarlockNonCollect(cards);
			Warrior(cards);
			WarriorNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
