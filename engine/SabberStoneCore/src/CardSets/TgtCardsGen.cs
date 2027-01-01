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
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class TgtCardsGen
	{
		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_AT_050t(cards);

			Define_AT_132_DRUID(cards);

			Define_AT_132_HUNTER(cards);

			Define_AT_132_MAGE(cards);

			Define_AT_132_PALADIN(cards);

			Define_AT_132_PRIEST(cards);

			Define_AT_132_ROGUE(cards);

			Define_AT_132_SHAMAN(cards);

			Define_AT_132_WARLOCK(cards);

			Define_AT_132_WARRIOR(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_AT_038(cards);

			Define_AT_039(cards);

			Define_AT_040(cards);

			Define_AT_041(cards);

			Define_AT_042(cards);

			Define_AT_045(cards);

			Define_AT_037(cards);

			Define_AT_043(cards);

			Define_AT_044(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_039e(cards);

			Define_AT_040e(cards);

			Define_AT_132_DRUIDe(cards);

			Define_AT_037t(cards);

			Define_AT_042a(cards);

			Define_AT_042b(cards);
			Define_AT_042t(cards);

			Define_AT_042t2(cards);

			Define_OG_044c(cards);

			Define_AT_037a(cards);

			Define_AT_037b(cards);



		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_AT_010(cards);

			Define_AT_057(cards);

			Define_AT_058(cards);

			Define_AT_059(cards);

			Define_AT_063(cards);

			Define_AT_063t(cards);

			Define_AT_056(cards);

			Define_AT_060(cards);

			Define_AT_061(cards);

			Define_AT_062(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_057o(cards);

			Define_AT_061e(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_AT_003(cards);

			Define_AT_006(cards);

			Define_AT_007(cards);

			Define_AT_008(cards);

			Define_AT_009(cards);

			Define_AT_001(cards);

			Define_AT_002(cards);

			Define_AT_004(cards);

			Define_AT_005(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_006e(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_AT_075(cards);

			Define_AT_076(cards);

			Define_AT_079(cards);

			Define_AT_081(cards);

			Define_AT_104(cards);

			Define_AT_073(cards);

			Define_AT_074(cards);

			Define_AT_078(cards);

			Define_AT_077(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_074e2(cards);

			Define_AT_075e(cards);

			Define_AT_081e(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_AT_011(cards);

			Define_AT_012(cards);

			Define_AT_014(cards);

			Define_AT_018(cards);

			Define_AT_116(cards);

			Define_AT_013(cards);

			Define_AT_015(cards);

			Define_AT_016(cards);

			Define_AT_055(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_014e(cards);

			Define_AT_016e(cards);

			Define_AT_116e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_AT_028(cards);

			Define_AT_029(cards);

			Define_AT_030(cards);

			Define_AT_031(cards);

			Define_AT_032(cards);

			Define_AT_036(cards);

			Define_AT_033(cards);

			Define_AT_035(cards);

			Define_AT_034(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_032e(cards);

			Define_AT_034e(cards);

			Define_AT_036t(cards);

			Define_AT_035t(cards);

			Define_AT_132_ROGUEt(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_AT_046(cards);

			Define_AT_047(cards);

			Define_AT_049(cards);

			Define_AT_052(cards);

			Define_AT_054(cards);

			Define_AT_048(cards);

			Define_AT_051(cards);

			Define_AT_053(cards);

			Define_AT_050(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_047e(cards);

			Define_AT_049e(cards);

			Define_AT_132_SHAMANa(cards);

			Define_AT_132_SHAMANb(cards);

			Define_AT_132_SHAMANc(cards);

			Define_AT_132_SHAMANd(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_AT_019(cards);

			Define_AT_020(cards);

			Define_AT_021(cards);

			Define_AT_023(cards);

			Define_AT_026(cards);

			Define_AT_027(cards);

			Define_AT_022(cards);

			Define_AT_024(cards);

			Define_AT_025(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_021e(cards);

			Define_AT_027e(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_AT_066(cards);

			Define_AT_067(cards);

			Define_AT_069(cards);

			Define_AT_071(cards);

			Define_AT_072(cards);

			Define_AT_130(cards);

			Define_AT_064(cards);

			Define_AT_068(cards);

			Define_AT_065(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_066e(cards);

			Define_AT_068e(cards);

			Define_AT_069e(cards);

			Define_AT_071e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_AT_017(cards);

			Define_AT_070(cards);

			Define_AT_080(cards);

			Define_AT_082(cards);

			Define_AT_083(cards);

			Define_AT_084(cards);

			Define_AT_085(cards);

			Define_AT_086(cards);

			Define_AT_087(cards);

			Define_AT_088(cards);

			Define_AT_089(cards);

			Define_AT_090(cards);

			Define_AT_091(cards);

			Define_AT_092(cards);

			Define_AT_093(cards);

			Define_AT_094(cards);

			Define_AT_095(cards);

			Define_AT_096(cards);

			Define_AT_097(cards);

			Define_AT_098(cards);

			Define_AT_099(cards);

			Define_AT_100(cards);

			Define_AT_101(cards);

			Define_AT_102(cards);

			Define_AT_103(cards);

			Define_AT_105(cards);

			Define_AT_106(cards);

			Define_AT_108(cards);

			Define_AT_109(cards);

			Define_AT_110(cards);

			Define_AT_111(cards);

			Define_AT_112(cards);

			Define_AT_113(cards);

			Define_AT_114(cards);

			Define_AT_115(cards);

			Define_AT_117(cards);

			Define_AT_118(cards);

			Define_AT_119(cards);

			Define_AT_120(cards);

			Define_AT_121(cards);

			Define_AT_122(cards);

			Define_AT_123(cards);

			Define_AT_124(cards);

			Define_AT_125(cards);

			Define_AT_127(cards);

			Define_AT_128(cards);

			Define_AT_129(cards);

			Define_AT_131(cards);

			Define_AT_132(cards);

			Define_AT_133(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_AT_011e(cards);

			Define_AT_013e(cards);

			Define_AT_017e(cards);

			Define_AT_019e(cards);

			Define_AT_024e(cards);
			Define_AT_028e(cards);

			Define_AT_029e(cards);

			Define_AT_041e(cards);

			Define_AT_045e(cards);

			Define_AT_045ee(cards);

			Define_AT_065e(cards);

			Define_AT_073e(cards);

			Define_AT_077e(cards);

			Define_AT_082e(cards);

			Define_AT_083e(cards);

			Define_AT_084e(cards);

			Define_AT_086e(cards);

			Define_AT_089e(cards);

			Define_AT_090e(cards);

			Define_AT_096e(cards);

			Define_AT_109e(cards);

			Define_AT_115e(cards);

			Define_AT_117e(cards);

			Define_AT_119e(cards);

			Define_AT_121e(cards);

			Define_AT_133e(cards);

			Define_AT_005t(cards);

			Define_AT_099t(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			HeroPowers(cards);
			Druid(cards);
			DruidNonCollect(cards);
			Hunter(cards);
			HunterNonCollect(cards);
			Mage(cards);
			MageNonCollect(cards);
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
