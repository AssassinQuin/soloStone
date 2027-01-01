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
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.Enchants.Enchants;
using SabberStoneCore.src.Loader;
using System.Collections;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	/// <summary>
	/// Core cardset.
	/// </summary>
	public partial class CoreCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_HERO_01(cards);

			Define_HERO_02(cards);

			Define_HERO_03(cards);

			Define_HERO_04(cards);

			Define_HERO_05(cards);

			Define_HERO_06(cards);

			Define_HERO_07(cards);

			Define_HERO_08(cards);

			Define_HERO_09(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_CS1h_001(cards);

			Define_CS2_017(cards);

			Define_CS2_034(cards);

			Define_CS2_049(cards);

			Define_CS2_056(cards);

			Define_CS2_083b(cards);

			Define_CS2_101(cards);

			Define_CS2_102(cards);

			Define_DS1h_292(cards);
		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_CS2_232(cards);

			Define_CS2_005(cards);

			Define_CS2_007(cards);

			Define_CS2_008(cards);

			Define_CS2_009(cards);

			Define_CS2_011(cards);

			Define_CS2_012(cards);

			Define_CS2_013(cards);

			Define_EX1_169(cards);

			Define_EX1_173(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_005o(cards);

			Define_CS2_009e(cards);

			Define_CS2_011o(cards);

			Define_CS2_017o(cards);

			Define_CS2_013t(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_CS2_237(cards);

			Define_DS1_070(cards);

			Define_DS1_175(cards);

			Define_DS1_178(cards);

			Define_CS2_084(cards);

			Define_DS1_183(cards);

			Define_DS1_184(cards);

			Define_DS1_185(cards);

			Define_EX1_539(cards);

			Define_NEW1_031(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_084e(cards);

			Define_DS1_070o(cards);

			Define_DS1_175o(cards);

			Define_DS1_178e(cards);

			Define_NEW1_033o(cards);

			Define_NEW1_032(cards);

			Define_NEW1_033(cards);

			Define_NEW1_034(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_CS2_033(cards);

			Define_CS2_022(cards);

			Define_CS2_023(cards);

			Define_CS2_024(cards);

			Define_CS2_025(cards);

			Define_CS2_026(cards);

			Define_CS2_027(cards);

			Define_CS2_029(cards);

			Define_CS2_032(cards);

			Define_EX1_277(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_022e(cards);

			Define_CS2_mirror(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_CS2_088(cards);

			Define_CS2_087(cards);

			Define_CS2_089(cards);

			Define_CS2_092(cards);

			Define_CS2_093(cards);

			Define_CS2_094(cards);

			Define_EX1_360(cards);

			Define_EX1_371(cards);

			Define_CS2_091(cards);

			Define_CS2_097(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_087e(cards);

			Define_CS2_092e(cards);

			Define_EX1_360e(cards);

			Define_CS2_101t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_CS2_235(cards);

			Define_CS1_112(cards);

			Define_CS1_113(cards);

			Define_CS1_130(cards);

			Define_CS2_003(cards);

			Define_CS2_004(cards);

			Define_CS2_234(cards);

			Define_CS2_236(cards);

			Define_EX1_192(cards);

			Define_EX1_622(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_004e(cards);

			Define_CS2_236e(cards);

			Define_EX1_019e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_EX1_191(cards);

			Define_CS2_072(cards);

			Define_CS2_074(cards);

			Define_CS2_075(cards);

			Define_CS2_076(cards);

			Define_CS2_077(cards);

			Define_EX1_129(cards);

			Define_EX1_278(cards);

			Define_EX1_581(cards);

			Define_CS2_080(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_083e(cards);

			Define_EX1_191e(cards);

			Define_CS2_082(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_CS2_042(cards);

			Define_EX1_565(cards);

			Define_EX1_587(cards);

			Define_CS2_037(cards);

			Define_CS2_039(cards);

			Define_CS2_041(cards);

			Define_CS2_045(cards);

			Define_CS2_046(cards);

			Define_EX1_244(cards);

			Define_EX1_246(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_041e(cards);

			Define_CS2_045e(cards);

			Define_CS2_046e(cards);

			Define_EX1_244e(cards);

			Define_EX1_246e(cards);

			Define_EX1_565o(cards);

			Define_CS2_050(cards);

			Define_CS2_051(cards);

			Define_CS2_052(cards);

			Define_NEW1_009(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_CS2_064(cards);

			Define_CS2_065(cards);

			Define_EX1_306(cards);

			Define_CS2_057(cards);

			Define_CS2_061(cards);

			Define_CS2_062(cards);

			Define_CS2_063(cards);

			Define_EX1_302(cards);

			Define_EX1_308(cards);

			Define_NEW1_003(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_063e(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_EX1_084(cards);

			Define_NEW1_011(cards);

			Define_CS2_103(cards);

			Define_CS2_105(cards);


			Define_CS2_108(cards);


			Define_CS2_114(cards);

			Define_EX1_400(cards);

			Define_EX1_606(cards);

			Define_CS2_106(cards);

			Define_CS2_112(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_103e2(cards);

			Define_CS2_105e(cards);

			Define_EX1_084e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_CS1_042(cards);

			Define_CS2_118(cards);

			Define_CS2_119(cards);

			Define_CS2_120(cards);

			Define_CS2_121(cards);

			Define_CS2_122(cards);

			Define_CS2_124(cards);

			Define_CS2_125(cards);

			Define_CS2_127(cards);

			Define_CS2_131(cards);

			Define_CS2_141(cards);

			Define_CS2_142(cards);

			Define_CS2_147(cards);

			Define_CS2_150(cards);

			Define_CS2_155(cards);

			Define_CS2_162(cards);

			Define_CS2_168(cards);

			Define_CS2_171(cards);

			Define_CS2_172(cards);

			Define_CS2_173(cards);

			Define_CS2_179(cards);

			Define_CS2_182(cards);

			Define_CS2_186(cards);

			Define_CS2_187(cards);

			Define_CS2_189(cards);

			Define_CS2_196(cards);

			Define_CS2_197(cards);

			Define_CS2_200(cards);

			Define_CS2_201(cards);

			Define_CS2_213(cards);

			Define_CS2_222(cards);

			Define_CS2_226(cards);

			Define_DS1_055(cards);

			Define_EX1_011(cards);

			Define_EX1_015(cards);

			Define_EX1_019(cards);

			Define_EX1_025(cards);

			Define_EX1_066(cards);

			Define_EX1_399(cards);

			Define_EX1_506(cards);

			Define_EX1_508(cards);

			Define_EX1_582(cards);

			Define_EX1_593(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_074e(cards);

			Define_CS2_122e(cards);

			Define_CS2_222o(cards);

			Define_CS2_226e(cards);

			Define_EX1_399e(cards);

			Define_EX1_508o(cards);

			Define_GAME_001(cards);

			Define_GAME_003(cards);

			Define_GAME_003e(cards);

			Define_GAME_004(cards);

			Define_GAME_005e(cards);

			Define_CS2_boar(cards);

			Define_CS2_tk1(cards);

			Define_EX1_025t(cards);

			Define_EX1_506a(cards);

			Define_GAME_002(cards);

			Define_hexfrog(cards);

			Define_skele11(cards);

			Define_GAME_005(cards);

			Define_GAME_006(cards);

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
