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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.Tasks.SimpleTasks.RitualTask;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class OgCardsGen
	{
		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_OG_006b(cards);
		}

		private static void Druid(Dictionary<string, CardDef> cards)
		{
			Define_OG_044(cards);

			Define_OG_051(cards);

			Define_OG_188(cards);

			Define_OG_202(cards);

			Define_OG_293(cards);

			Define_OG_313(cards);

			Define_OG_047(cards);

			Define_OG_048(cards);

			Define_OG_195(cards);

		}

		private static void DruidNonCollect(Dictionary<string, CardDef> cards)
		{
			Define_OG_045a(cards);

			Define_OG_047e(cards);

			Define_OG_048e(cards);

			Define_OG_051e(cards);

			Define_OG_202ae(cards);

			Define_OG_195c(cards);

			Define_OG_202c(cards);

			Define_OG_047a(cards);

			Define_OG_047b(cards);

			Define_OG_195a(cards);

			Define_OG_195b(cards);

			Define_OG_202a(cards);

			Define_OG_202b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_OG_179(cards);

			Define_OG_216(cards);

			Define_OG_292(cards);

			Define_OG_308(cards);

			Define_OG_309(cards);

			Define_OG_325(cards);

			Define_OG_045(cards);

			Define_OG_061(cards);

			Define_OG_211(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_061t(cards);

			Define_OG_216a(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_OG_083(cards);

			Define_OG_085(cards);

			Define_OG_087(cards);

			Define_OG_120(cards);

			Define_OG_207(cards);

			Define_OG_303(cards);

			Define_OG_081(cards);

			Define_OG_086(cards);

			Define_OG_090(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_OG_006(cards);

			Define_OG_221(cards);

			Define_OG_229(cards);

			Define_OG_310(cards);

			Define_OG_198(cards);

			Define_OG_223(cards);

			Define_OG_273(cards);

			Define_OG_311(cards);

			Define_OG_222(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_222e(cards);

			Define_OG_006a(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_OG_096(cards);

			Define_OG_234(cards);

			Define_OG_316(cards);

			Define_OG_334(cards);

			Define_OG_335(cards);

			Define_OG_094(cards);

			Define_OG_100(cards);

			Define_OG_101(cards);

			Define_OG_104(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_094e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_OG_070(cards);

			Define_OG_080(cards);

			Define_OG_267(cards);

			Define_OG_282(cards);

			Define_OG_291(cards);

			Define_OG_330(cards);

			Define_OG_072(cards);

			Define_OG_073(cards);

			Define_OG_176(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_070e(cards);

			Define_OG_267e(cards);

			Define_OG_080b(cards);

			Define_OG_080c(cards);

			Define_OG_080d(cards);

			Define_OG_080e(cards);

			Define_OG_080f(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_OG_024(cards);

			Define_OG_026(cards);

			Define_OG_028(cards);

			Define_OG_209(cards);

			Define_OG_328(cards);

			Define_OG_023(cards);

			Define_OG_027(cards);

			Define_OG_206(cards);

			Define_OG_031(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_031a(cards);

			Define_TB_OG_027(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_OG_109(cards);

			Define_OG_113(cards);

			Define_OG_121(cards);

			Define_OG_241(cards);

			Define_OG_302(cards);

			Define_OG_114(cards);

			Define_OG_116(cards);

			Define_OG_118(cards);

			Define_OG_239(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_113e(cards);

			Define_OG_114a(cards);

			Define_OG_241a(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_OG_149(cards);

			Define_OG_218(cards);

			Define_OG_220(cards);

			Define_OG_301(cards);

			Define_OG_312(cards);

			Define_OG_315(cards);

			Define_OG_276(cards);

			Define_OG_314(cards);

			Define_OG_033(cards);
		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_OG_312e(cards);

			Define_OG_314b(cards);

			Define_OG_058(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_OG_034(cards);

			Define_OG_042(cards);

			Define_OG_082(cards);

			Define_OG_102(cards);

			Define_OG_122(cards);

			Define_OG_123(cards);

			Define_OG_131(cards);

			Define_OG_133(cards);

			Define_OG_134(cards);

			Define_OG_138(cards);

			Define_OG_141(cards);

			Define_OG_142(cards);

			Define_OG_145(cards);

			Define_OG_147(cards);

			Define_OG_150(cards);

			Define_OG_151(cards);

			Define_OG_152(cards);

			Define_OG_153(cards);

			Define_OG_156(cards);

			Define_OG_158(cards);

			Define_OG_161(cards);

			Define_OG_162(cards);

			Define_OG_173(cards);

			Define_OG_174(cards);

			Define_OG_200(cards);

			Define_OG_247(cards);

			Define_OG_248(cards);

			Define_OG_249(cards);

			Define_OG_254(cards);

			Define_OG_255(cards);

			Define_OG_256(cards);

			Define_OG_271(cards);

			Define_OG_272(cards);

			Define_OG_280(cards);

			Define_OG_281(cards);

			Define_OG_283(cards);

			Define_OG_284(cards);

			Define_OG_286(cards);

			Define_OG_290(cards);

			Define_OG_295(cards);

			Define_OG_300(cards);

			Define_OG_317(cards);

			Define_OG_318(cards);

			Define_OG_320(cards);

			Define_OG_321(cards);

			Define_OG_322(cards);

			Define_OG_323(cards);

			Define_OG_326(cards);

			Define_OG_327(cards);

			Define_OG_337(cards);

			Define_OG_338(cards);

			Define_OG_339(cards);

			Define_OG_340(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_010e(cards);

			Define_OG_023t(cards);

			Define_OG_080ae(cards);

			Define_OG_080de(cards);

			Define_OG_080ee(cards);

			Define_OG_102e(cards);

			Define_OG_104e(cards);

			Define_OG_118e(cards);

			Define_OG_118f(cards);

			Define_OG_121e(cards);

			Define_OG_123e(cards);

			Define_OG_138e(cards);

			Define_OG_150e(cards);

			Define_OG_158e(cards);

			Define_OG_174e(cards);

			Define_OG_188e(cards);

			Define_OG_195e(cards);

			Define_OG_200e(cards);

			Define_OG_218e(cards);

			Define_OG_223e(cards);

			Define_OG_254e(cards);

			Define_OG_256e(cards);

			Define_OG_271e(cards);

			Define_OG_281e(cards);

			Define_OG_282e(cards);

			Define_OG_284e(cards);

			Define_OG_290e(cards);

			Define_OG_291e(cards);

			Define_OG_292e(cards);

			Define_OG_293e(cards);

			Define_OG_293f(cards);

			Define_OG_300e(cards);

			Define_OG_302e(cards);

			Define_OG_303e(cards);

			Define_OG_311e(cards);

			Define_OG_313e(cards);

			Define_OG_315e(cards);

			Define_OG_316k(cards);

			Define_OG_320e(cards);

			Define_OG_321e(cards);

			Define_OG_337e(cards);

			Define_OG_339e(cards);

			Define_OG_156a(cards);

			Define_OG_173a(cards);

			Define_OG_249a(cards);

			Define_OG_270a(cards);

			Define_OG_272t(cards);

			Define_OG_279(cards);

			Define_OG_318t(cards);

			Define_OG_319(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			HeroPowers(cards);
			Druid(cards);
			DruidNonCollect(cards);
			Hunter(cards);
			HunterNonCollect(cards);
			Mage(cards);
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
