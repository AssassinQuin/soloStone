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
		/// <summary>
		/// Expert cardset.
		/// </summary>
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_EX1_323h(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_EX1_625t(cards);

			Define_EX1_625t2(cards);

			Define_EX1_tk33(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_EX1_165(cards);

			Define_EX1_166(cards);

			Define_EX1_178(cards);

			Define_EX1_573(cards);

			Define_NEW1_008(cards);

			Define_EX1_154(cards);

			Define_EX1_155(cards);

			Define_EX1_158(cards);

			Define_EX1_160(cards);

			Define_EX1_164(cards);

			Define_EX1_183(cards);

			Define_EX1_570(cards);

			Define_EX1_571(cards);

			Define_EX1_578(cards);

			Define_NEW1_007(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_155ae(cards);

			Define_EX1_155be(cards);

			Define_EX1_158e(cards);

			Define_EX1_160be(cards);

			Define_EX1_178ae(cards);

			Define_EX1_178be(cards);

			Define_EX1_183e(cards);

			Define_EX1_573ae(cards);

			Define_EX1_158t(cards);

			Define_EX1_160t(cards);

			Define_EX1_165t1(cards);

			Define_EX1_165t2(cards);

			Define_EX1_573t(cards);

			Define_EX1_tk9(cards);

			Define_OG_044a(cards);

			Define_EX1_154a(cards);

			Define_EX1_154b(cards);

			Define_EX1_155a(cards);

			Define_EX1_155b(cards);

			Define_EX1_160a(cards);

			Define_EX1_160b(cards);

			Define_EX1_164a(cards);

			Define_EX1_164b(cards);

			Define_EX1_165a(cards);

			Define_EX1_165b(cards);

			Define_EX1_166a(cards);

			Define_EX1_166b(cards);

			Define_EX1_178a(cards);

			Define_EX1_178b(cards);

			Define_EX1_573a(cards);

			Define_EX1_573b(cards);

			Define_NEW1_007a(cards);

			Define_NEW1_007b(cards);

			Define_NEW1_008a(cards);

			Define_NEW1_008b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_EX1_531(cards);

			Define_EX1_534(cards);

			Define_EX1_543(cards);

			Define_EX1_533(cards);

			Define_EX1_537(cards);

			Define_EX1_538(cards);

			Define_EX1_544(cards);

			Define_EX1_549(cards);

			Define_EX1_554(cards);

			Define_EX1_609(cards);

			Define_EX1_610(cards);

			Define_EX1_611(cards);

			Define_EX1_617(cards);

			Define_DS1_188(cards);

			Define_EX1_536(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DS1_188e(cards);

			Define_EX1_531e(cards);

			Define_EX1_536e(cards);

			Define_EX1_549o(cards);

			Define_EX1_611e(cards);

			Define_EX1_534t(cards);

			Define_EX1_538t(cards);

			Define_EX1_554t(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_EX1_274(cards);

			Define_EX1_559(cards);

			Define_EX1_608(cards);

			Define_EX1_612(cards);

			Define_NEW1_012(cards);

			Define_CS2_028(cards);

			Define_EX1_179(cards);

			Define_EX1_180(cards);

			Define_EX1_275(cards);

			Define_EX1_279(cards);

			Define_EX1_287(cards);

			Define_EX1_289(cards);

			Define_EX1_294(cards);

			Define_EX1_594(cards);

			Define_tt_010(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_274e(cards);

			Define_EX1_612o(cards);

			Define_NEW1_012o(cards);

			Define_tt_010a(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_EX1_362(cards);

			Define_EX1_382(cards);

			Define_EX1_383(cards);

			Define_EX1_130(cards);

			Define_EX1_132(cards);

			Define_EX1_136(cards);

			Define_EX1_184(cards);

			Define_EX1_354(cards);

			Define_EX1_355(cards);

			Define_EX1_363(cards);

			Define_EX1_365(cards);

			Define_EX1_379(cards);

			Define_EX1_384(cards);

			Define_EX1_619(cards);

			Define_EX1_366(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_EX1_355e(cards);

			Define_EX1_363e(cards);

			Define_EX1_363e2(cards);

			Define_EX1_366e(cards);

			Define_EX1_379e(cards);

			Define_EX1_382e(cards);

			Define_EX1_619e(cards);

			Define_EX1_130a(cards);

			Define_EX1_383t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_EX1_091(cards);

			Define_EX1_335(cards);

			Define_EX1_341(cards);

			Define_EX1_350(cards);

			Define_EX1_591(cards);

			Define_EX1_623(cards);

			Define_CS1_129(cards);

			Define_EX1_332(cards);

			Define_EX1_334(cards);

			Define_EX1_339(cards);

			Define_EX1_345(cards);

			Define_EX1_621(cards);

			Define_EX1_624(cards);

			Define_EX1_625(cards);

			Define_EX1_626(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS1_129e(cards);

			Define_EX1_334e(cards);

			Define_EX1_623e(cards);

			Define_EX1_tk31(cards);

			Define_EX1_345t(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_EX1_131(cards);

			Define_EX1_134(cards);

			Define_EX1_522(cards);

			Define_EX1_613(cards);

			Define_NEW1_005(cards);

			Define_NEW1_014(cards);

			Define_CS2_073(cards);

			Define_CS2_233(cards);

			Define_EX1_124(cards);

			Define_EX1_126(cards);

			Define_EX1_137(cards);

			Define_EX1_144(cards);

			Define_EX1_145(cards);

			Define_EX1_182(cards);

			Define_EX1_133(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_073e(cards);

			Define_CS2_073e2(cards);

			Define_EX1_145o(cards);

			Define_EX1_613e(cards);

			Define_NEW1_014e(cards);

			Define_EX1_131t(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_EX1_243(cards);

			Define_EX1_250(cards);

			Define_EX1_258(cards);

			Define_EX1_575(cards);

			Define_NEW1_010(cards);

			Define_CS2_038(cards);

			Define_CS2_053(cards);

			Define_EX1_238(cards);

			Define_EX1_241(cards);

			Define_EX1_245(cards);

			Define_EX1_248(cards);

			Define_EX1_251(cards);

			Define_EX1_259(cards);

			Define_EX1_247(cards);

			Define_EX1_567(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_038e(cards);

			Define_CS2_053e(cards);

			Define_EX1_258e(cards);

			Define_EX1_tk11(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_CS2_059(cards);

			Define_EX1_185(cards);

			Define_EX1_301(cards);

			Define_EX1_304(cards);

			Define_EX1_313(cards);

			Define_EX1_315(cards);

			Define_EX1_315e(cards);

			Define_EX1_319(cards);

			Define_EX1_323(cards);

			Define_EX1_181(cards);

			Define_EX1_303(cards);

			Define_EX1_309(cards);

			Define_EX1_312(cards);

			Define_EX1_317(cards);

			Define_EX1_320(cards);

			Define_EX1_596(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_059o(cards);

			Define_EX1_185e(cards);

			Define_EX1_304e(cards);

			Define_EX1_596e(cards);

			Define_EX1_317t(cards);

			Define_EX1_tk34(cards);

			Define_EX1_323w(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_EX1_398(cards);

			Define_EX1_402(cards);

			Define_EX1_414(cards);

			Define_EX1_603(cards);

			Define_EX1_604(cards);

			Define_CS2_104(cards);

			Define_EX1_391(cards);

			Define_EX1_392(cards);

			Define_EX1_407(cards);

			Define_EX1_408(cards);

			Define_EX1_409(cards);

			Define_EX1_410(cards);

			Define_EX1_607(cards);

			Define_NEW1_036(cards);

			Define_EX1_411(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_104e(cards);

			Define_EX1_409e(cards);

			Define_EX1_411e(cards);

			Define_EX1_411e2(cards);

			Define_EX1_414e(cards);

			Define_EX1_603e(cards);

			Define_EX1_604o(cards);

			Define_EX1_607e(cards);

			Define_NEW1_036e(cards);

			Define_NEW1_036e2(cards);

			Define_EX1_398t(cards);

			Define_EX1_409t(cards);

		}

		private static void DreamNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DREAM_01(cards);

			Define_DREAM_03(cards);

			Define_DREAM_02(cards);

			Define_DREAM_04(cards);

			Define_DREAM_05(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_CS1_069(cards);

			Define_CS2_117(cards);

			Define_CS2_146(cards);

			Define_CS2_151(cards);

			Define_CS2_161(cards);

			Define_CS2_169(cards);

			Define_CS2_181(cards);

			Define_CS2_188(cards);

			Define_CS2_203(cards);

			Define_CS2_221(cards);

			Define_CS2_227(cards);

			Define_CS2_231(cards);

			Define_EX1_001(cards);

			Define_EX1_002(cards);

			Define_EX1_004(cards);

			Define_EX1_005(cards);

			Define_EX1_006(cards);

			Define_EX1_007(cards);

			Define_EX1_008(cards);

			Define_EX1_009(cards);

			Define_EX1_010(cards);

			Define_EX1_012(cards);

			Define_EX1_014(cards);

			Define_EX1_017(cards);

			Define_EX1_020(cards);

			Define_EX1_021(cards);

			Define_EX1_023(cards);

			Define_EX1_028(cards);

			Define_EX1_029(cards);

			Define_EX1_032(cards);

			Define_EX1_033(cards);

			Define_EX1_043(cards);

			Define_EX1_044(cards);

			Define_EX1_045(cards);

			Define_EX1_046(cards);

			Define_EX1_048(cards);

			Define_EX1_049(cards);

			Define_EX1_055(cards);

			Define_EX1_057(cards);

			Define_EX1_058(cards);

			Define_EX1_059(cards);

			Define_EX1_067(cards);

			Define_EX1_076(cards);

			Define_EX1_080(cards);

			Define_EX1_082(cards);

			Define_EX1_083(cards);

			Define_EX1_085(cards);

			Define_EX1_089(cards);

			Define_EX1_093(cards);

			Define_EX1_095(cards);

			Define_EX1_096(cards);

			Define_EX1_097(cards);

			Define_EX1_100(cards);

			Define_EX1_102(cards);

			Define_EX1_103(cards);

			Define_EX1_105(cards);

			Define_EX1_110(cards);

			Define_EX1_116(cards);

			Define_EX1_162(cards);

			Define_EX1_170(cards);

			Define_EX1_186(cards);

			Define_EX1_187(cards);

			Define_EX1_188(cards);

			Define_EX1_189(cards);

			Define_EX1_190(cards);

			Define_EX1_249(cards);

			Define_EX1_283(cards);

			Define_EX1_390(cards);

			Define_EX1_393(cards);

			Define_EX1_396(cards);

			Define_EX1_405(cards);

			Define_EX1_412(cards);

			Define_EX1_507(cards);

			Define_EX1_509(cards);

			Define_EX1_556(cards);

			Define_EX1_557(cards);

			Define_EX1_558(cards);

			Define_EX1_560(cards);

			Define_EX1_561(cards);

			Define_EX1_562(cards);

			Define_EX1_563(cards);

			Define_EX1_564(cards);

			Define_EX1_572(cards);

			Define_EX1_577(cards);

			Define_EX1_583(cards);

			Define_EX1_584(cards);

			Define_EX1_586(cards);

			Define_EX1_590(cards);

			Define_EX1_595(cards);

			Define_EX1_597(cards);

			Define_EX1_614(cards);

			Define_EX1_616(cards);

			Define_NEW1_017(cards);

			Define_NEW1_018(cards);

			Define_NEW1_019(cards);

			Define_NEW1_020(cards);

			Define_NEW1_021(cards);

			Define_NEW1_022(cards);

			Define_NEW1_023(cards);

			Define_NEW1_024(cards);

			Define_NEW1_025(cards);

			Define_NEW1_026(cards);

			Define_NEW1_027(cards);

			Define_NEW1_029(cards);

			Define_NEW1_030(cards);

			Define_NEW1_037(cards);

			Define_NEW1_038(cards);

			Define_NEW1_040(cards);

			Define_NEW1_041(cards);

			Define_tt_004(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CS2_181e(cards);

			Define_CS2_188o(cards);

			Define_CS2_221e(cards);

			Define_DREAM_05e(cards);

			Define_EX1_001e(cards);

			Define_EX1_004e(cards);

			Define_EX1_009e(cards);

			Define_EX1_014te(cards);

			Define_EX1_043e(cards);

			Define_EX1_044e(cards);

			Define_EX1_046e(cards);

			Define_EX1_055o(cards);

			Define_EX1_059e(cards);

			Define_EX1_080o(cards);

			Define_EX1_093e(cards);

			Define_EX1_103e(cards);

			Define_EX1_187e(cards);

			Define_EX1_162o(cards);

			Define_EX1_390e(cards);

			Define_EX1_393e(cards);

			Define_EX1_412e(cards);

			Define_EX1_509e(cards);

			Define_EX1_561e(cards);



			Define_EX1_570e(cards);

			Define_EX1_584e(cards);

			Define_EX1_590e(cards);

			Define_KARA_08_04e(cards);

			Define_NEW1_017e(cards);

			Define_NEW1_018e(cards);

			Define_NEW1_024o(cards);

			Define_NEW1_025e(cards);

			Define_NEW1_029t(cards);

			Define_NEW1_037e(cards);

			Define_NEW1_038o(cards);

			Define_tt_004o(cards);

			Define_CS2_152(cards);

			Define_ds1_whelptoken(cards);

			Define_EX1_110t(cards);

			Define_EX1_116t(cards);

			Define_EX1_598(cards);

			Define_EX1_614t(cards);

			Define_EX1_finkle(cards);

			Define_EX1_tk28(cards);

			Define_EX1_tk29(cards);

			Define_NEW1_026t(cards);

			Define_NEW1_040t(cards);

			Define_skele21(cards);

			Define_EX1_014t(cards);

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
			DreamNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
