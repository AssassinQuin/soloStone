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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GvgCardsGen
	{
		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_GVG_030(cards);

			Define_GVG_032(cards);

			Define_GVG_034(cards);

			Define_GVG_035(cards);

			Define_GVG_080(cards);

			Define_GVG_031(cards);

			Define_GVG_033(cards);

			Define_GVG_041(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_030ae(cards);

			Define_GVG_030be(cards);

			Define_GVG_041c(cards);

			Define_GVG_080t(cards);

			Define_GVG_030a(cards);

			Define_GVG_030b(cards);

			Define_GVG_032a(cards);

			Define_GVG_032b(cards);

			Define_GVG_041a(cards);

			Define_GVG_041b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_GVG_046(cards);

			Define_GVG_048(cards);

			Define_GVG_049(cards);

			Define_GVG_087(cards);

			Define_GVG_017(cards);

			Define_GVG_026(cards);

			Define_GVG_073(cards);

			Define_GVG_043(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_043e(cards);

			Define_GVG_046e(cards);

			Define_GVG_048e(cards);

			Define_GVG_049e(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_GVG_002(cards);

			Define_GVG_004(cards);

			Define_GVG_007(cards);

			Define_GVG_122(cards);

			Define_GVG_123(cards);

			Define_GVG_001(cards);

			Define_GVG_003(cards);

			Define_GVG_005(cards);

		}

		//private static void MageNonCollect(IDictionary<string, CardDef> cards)
		//{

		//}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_GVG_058(cards);

			Define_GVG_060(cards);

			Define_GVG_062(cards);

			Define_GVG_063(cards);

			Define_GVG_101(cards);

			Define_GVG_057(cards);

			Define_GVG_061(cards);

			Define_GVG_059(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_060e(cards);

			Define_GVG_101e(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_GVG_009(cards);

			Define_GVG_011(cards);

			Define_GVG_014(cards);

			Define_GVG_072(cards);

			Define_GVG_083(cards);

			Define_GVG_008(cards);

			Define_GVG_010(cards);

			Define_GVG_012(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_014a(cards);

			Define_GVG_069a(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_GVG_023(cards);

			Define_GVG_025(cards);

			Define_GVG_027(cards);

			Define_GVG_028(cards);

			Define_GVG_088(cards);

			Define_GVG_022(cards);

			Define_GVG_047(cards);

			Define_GVG_024(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_027e(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_GVG_037(cards);

			Define_GVG_039(cards);

			Define_GVG_040(cards);

			Define_GVG_042(cards);

			Define_GVG_066(cards);

			Define_GVG_029(cards);

			Define_GVG_038(cards);

			Define_GVG_036(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_036e(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_GVG_018(cards);

			Define_GVG_020(cards);

			Define_GVG_021(cards);

			Define_GVG_077(cards);

			Define_GVG_100(cards);

			Define_GVG_015(cards);

			Define_GVG_019(cards);

			Define_GVG_045(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_019e(cards);

			Define_GVG_021e(cards);

			Define_GVG_100e(cards);

			Define_GVG_045t(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_GVG_051(cards);

			Define_GVG_053(cards);

			Define_GVG_055(cards);

			Define_GVG_056(cards);

			Define_GVG_086(cards);

			Define_GVG_050(cards);

			Define_GVG_052(cards);

			Define_GVG_054(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_051e(cards);

			Define_GVG_055e(cards);

			Define_GVG_086e(cards);

			Define_GVG_056t(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_GVG_006(cards);

			Define_GVG_013(cards);

			Define_GVG_016(cards);

			Define_GVG_044(cards);

			Define_GVG_064(cards);

			Define_GVG_065(cards);

			Define_GVG_067(cards);

			Define_GVG_068(cards);

			Define_GVG_069(cards);

			Define_GVG_070(cards);

			Define_GVG_071(cards);

			Define_GVG_074(cards);

			Define_GVG_075(cards);

			Define_GVG_076(cards);

			Define_GVG_078(cards);

			Define_GVG_079(cards);

			Define_GVG_081(cards);

			Define_GVG_082(cards);

			Define_GVG_084(cards);

			Define_GVG_085(cards);

			Define_GVG_089(cards);

			Define_GVG_090(cards);

			Define_GVG_091(cards);

			Define_GVG_092(cards);

			Define_GVG_093(cards);

			Define_GVG_094(cards);

			Define_GVG_095(cards);

			Define_GVG_096(cards);

			Define_GVG_097(cards);

			Define_GVG_098(cards);

			Define_GVG_099(cards);

			Define_GVG_102(cards);

			Define_GVG_103(cards);

			Define_GVG_104(cards);

			Define_GVG_105(cards);

			Define_GVG_106(cards);

			Define_GVG_107(cards);

			Define_GVG_108(cards);

			Define_GVG_109(cards);

			Define_GVG_110(cards);

			Define_GVG_111(cards);

			Define_GVG_112(cards);

			Define_GVG_113(cards);

			Define_GVG_114(cards);

			Define_GVG_115(cards);

			Define_GVG_116(cards);

			Define_GVG_117(cards);

			Define_GVG_118(cards);

			Define_GVG_119(cards);

			Define_GVG_120(cards);

			Define_GVG_121(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GVG_010b(cards);

			Define_GVG_011a(cards);

			Define_GVG_022a(cards);

			Define_GVG_022b(cards);

			Define_GVG_023a(cards);

			Define_GVG_057a(cards);

			Define_GVG_063a(cards);

			Define_GVG_067a(cards);

			Define_GVG_068a(cards);

			Define_GVG_076a(cards);

			Define_GVG_102e(cards);

			Define_GVG_104a(cards);

			Define_GVG_106e(cards);

			Define_PART_001e(cards);

			Define_PART_004e(cards);

			Define_PART_006a(cards);

			Define_PART_007e(cards);

			Define_GVG_092t(cards);

			Define_GVG_110t(cards);

			Define_GVG_111t(cards);

			Define_GVG_028t(cards);

			Define_PART_001(cards);

			Define_PART_002(cards);

			Define_PART_003(cards);

			Define_PART_004(cards);

			Define_PART_005(cards);

			Define_PART_006(cards);

			Define_PART_007(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Druid(cards);
			DruidNonCollect(cards);
			Hunter(cards);
			HunterNonCollect(cards);
			Mage(cards);
			//MageNonCollect(cards);
			Paladin(cards);
			PaladinNonCollect(cards);
			Priest(cards);
			PriestNonCollect(cards);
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
