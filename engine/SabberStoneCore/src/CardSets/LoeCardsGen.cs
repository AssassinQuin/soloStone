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
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class LoeCardsGen
	{
		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_LOE_050(cards);

			Define_LOE_051(cards);

			Define_LOE_115(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_115a(cards);

			Define_LOE_115b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_LOE_020(cards);

			Define_LOE_021(cards);

			Define_LOE_105(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_105e(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_LOE_003(cards);

			Define_LOE_119(cards);

			Define_LOE_002(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_002t(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_LOE_017(cards);

			Define_LOE_026(cards);

			Define_LOE_027(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_017e(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_LOE_006(cards);

			Define_LOE_104(cards);

			Define_LOE_111(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_LOE_010(cards);

			Define_LOE_012(cards);

			Define_LOE_019(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_019e(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_LOE_016(cards);

			Define_LOE_018(cards);

			Define_LOE_113(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_018e(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_LOE_023(cards);

			Define_LOE_116(cards);

			Define_LOE_007(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_009e(cards);

			Define_LOE_007t(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_LOE_009(cards);

			Define_LOE_022(cards);

			Define_LOE_118(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_118e(cards);

			Define_LOE_009t(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_LOE_011(cards);

			Define_LOE_029(cards);

			Define_LOE_038(cards);

			Define_LOEA10_3(cards);

			Define_LOE_039(cards);

			Define_LOE_046(cards);

			Define_LOE_047(cards);

			Define_LOE_053(cards);

			Define_LOE_061(cards);

			Define_LOE_073(cards);

			Define_LOE_076(cards);

			Define_LOE_077(cards);

			Define_LOE_079(cards);

			Define_LOE_086(cards);

			Define_LOE_089(cards);

			Define_LOE_092(cards);

			Define_LOE_107(cards);

			Define_LOE_110(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOE_030e(cards);

			Define_LOE_038e(cards);

			Define_LOE_061e(cards);

			Define_LOE_073e(cards);

			Define_LOE_077e(cards);

			Define_LOE_113e(cards);

			Define_LOE_016t(cards);

			Define_LOE_019t2(cards);

			Define_LOE_024t(cards);

			Define_LOEA16_3(cards);

			Define_LOEA16_3e(cards);

			Define_LOEA16_4(cards);

			Define_LOEA16_5(cards);

			Define_LOEA16_5t(cards);

			Define_LOE_089t(cards);

			Define_LOE_089t2(cards);

			Define_LOE_089t3(cards);

			Define_LOE_008(cards);

			Define_LOE_008H(cards);

			Define_LOE_019t(cards);

			Define_LOE_110t(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Druid(cards);
			DruidNonCollect(cards);
			Hunter(cards);
			HunterNonCollect(cards);
			Mage(cards);
			MageNonCollect(cards);
			Paladin(cards);
			PaladinNonCollect(cards);
			Priest(cards);
			Rogue(cards);
			RogueNonCollect(cards);
			Shaman(cards);
			ShamanNonCollect(cards);
			Warlock(cards);
			WarlockNonCollect(cards);
			Warrior(cards);
			WarriorNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
