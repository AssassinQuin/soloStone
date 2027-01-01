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
using System;
using System.Collections.Generic;
using System.Linq;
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
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class LootapaloozaCardsGen
	{
		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_048(cards);

			Define_LOOT_056(cards);

			Define_LOOT_314(cards);

			Define_LOOT_329(cards);

			Define_LOOT_351(cards);

			Define_LOOT_047(cards);

			Define_LOOT_051(cards);

			Define_LOOT_054(cards);

			Define_LOOT_309(cards);

			Define_LOOT_392(cards);

		}

		private static void DruidNonCollect(Dictionary<string, CardDef> cards)
		{
			Define_LOOT_051t1(cards);

			Define_LOOT_051t2(cards);

			Define_LOOT_054b(cards);

			Define_LOOT_054c(cards);

			Define_LOOT_054d(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_078(cards);

			Define_LOOT_511(cards);

			Define_LOOT_520(cards);

			Define_LOOT_077(cards);

			Define_LOOT_079(cards);

			Define_LOOT_080(cards);

			Define_LOOT_217(cards);

			Define_LOOT_522(cards);

			Define_LOOT_085(cards);

			Define_LOOT_222(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_077t(cards);

			Define_LOOT_080t2(cards);

			Define_LOOT_080t3(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_170(cards);

			Define_LOOT_231(cards);

			Define_LOOT_535(cards);

			Define_LOOT_537(cards);

			Define_LOOT_101(cards);

			Define_LOOT_103(cards);

			Define_LOOT_104(cards);

			Define_LOOT_106(cards);

			Define_LOOT_172(cards);

			Define_LOOT_108(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_104e(cards);

			Define_LOOT_535t(cards);

			Define_LOOT_103t1(cards);

			Define_LOOT_103t2(cards);

			Define_LOOT_106t(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_216(cards);

			Define_LOOT_313(cards);

			Define_LOOT_363(cards);

			Define_LOOT_398(cards);

			Define_LOOT_088(cards);

			Define_LOOT_091(cards);

			Define_LOOT_093(cards);

			Define_LOOT_333(cards);

			Define_LOOT_286(cards);

			Define_LOOT_500(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_091t(cards);

			Define_LOOT_091t1t(cards);

			Define_LOOT_091t2t(cards);

			Define_LOOT_091t1(cards);

			Define_LOOT_091t2(cards);

			Define_LOOT_286t1(cards);

			Define_LOOT_286t2(cards);

			Define_LOOT_286t3(cards);

			Define_LOOT_286t4(cards);

			Define_LOOT_500d(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_410(cards);

			Define_LOOT_528(cards);

			Define_LOOT_534(cards);

			Define_LOOT_538(cards);

			Define_LOOT_008(cards);

			Define_LOOT_187(cards);

			Define_LOOT_278(cards);

			Define_LOOT_353(cards);

			Define_LOOT_507(cards);

			Define_LOOT_209(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_538e(cards);

			Define_LOOT_538e2(cards);

			Define_LOOT_209t(cards);

			Define_LOOT_278t1(cards);

			Define_LOOT_278t2(cards);

			Define_LOOT_278t3(cards);

			Define_LOOT_278t4(cards);

			Define_LOOT_507t(cards);

			Define_LOOT_507t2(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_026(cards);

			Define_LOOT_033(cards);

			Define_LOOT_165(cards);

			Define_LOOT_211(cards);

			Define_LOOT_412(cards);

			Define_LOOT_204(cards);

			Define_LOOT_210(cards);

			Define_LOOT_214(cards);

			Define_LOOT_503(cards);

			Define_LOOT_542(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_542e(cards);

			Define_LOOT_026t(cards);

			Define_LOOT_026e(cards);

			Define_LOOT_503t(cards);

			Define_LOOT_503t2(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_062(cards);

			Define_LOOT_358(cards);

			Define_LOOT_517(cards);

			Define_LOOT_518(cards);

			Define_LOOT_060(cards);

			Define_LOOT_064(cards);

			Define_LOOT_344(cards);

			Define_LOOT_373(cards);

			Define_LOOT_504(cards);

			Define_LOOT_506(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_344e(cards);

			Define_LOOT_064t1(cards);

			Define_LOOT_064t2(cards);

			Define_LOOT_504t(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_013(cards);

			Define_LOOT_014(cards);

			Define_LOOT_018(cards);

			Define_LOOT_306(cards);

			Define_LOOT_368(cards);

			Define_LOOT_415(cards);

			Define_LOOT_017(cards);

			Define_LOOT_043(cards);

			Define_LOOT_417(cards);

			Define_LOOT_420(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_415t1t(cards);

			Define_LOOT_415t2t(cards);

			Define_LOOT_415t3t(cards);

			Define_LOOT_415t4t(cards);

			Define_LOOT_415t5t(cards);

			Define_LOOT_415t6(cards);

			Define_LOOT_043t2(cards);

			Define_LOOT_043t3(cards);

			Define_LOOT_415t1(cards);

			Define_LOOT_415t2(cards);

			Define_LOOT_415t3(cards);

			Define_LOOT_415t4(cards);

			Define_LOOT_415t5(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_041(cards);

			Define_LOOT_365(cards);

			Define_LOOT_367(cards);

			Define_LOOT_519(cards);

			Define_LOOT_203(cards);

			Define_LOOT_285(cards);

			Define_LOOT_364(cards);

			Define_LOOT_370(cards);

			Define_LOOT_044(cards);

			Define_LOOT_380(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_528e(cards);

			Define_LOOT_203t4(cards);

			Define_LOOT_285t3t(cards);

			Define_LOOT_203t2(cards);

			Define_LOOT_203t3(cards);

			Define_LOOT_285t(cards);

			Define_LOOT_285t2(cards);

			Define_LOOT_285t3(cards);

			Define_LOOT_285t4(cards);

			Define_LOOT_285t4t(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_069(cards);

			Define_LOOT_111(cards);

			Define_LOOT_117(cards);

			Define_LOOT_118(cards);

			Define_LOOT_122(cards);

			Define_LOOT_124(cards);

			Define_LOOT_125(cards);

			Define_LOOT_130(cards);

			Define_LOOT_131(cards);

			Define_LOOT_132(cards);

			Define_LOOT_134(cards);

			Define_LOOT_136(cards);

			Define_LOOT_137(cards);

			Define_LOOT_144(cards);

			Define_LOOT_149(cards);

			Define_LOOT_150(cards);

			Define_LOOT_152(cards);

			Define_LOOT_153(cards);

			Define_LOOT_154(cards);

			Define_LOOT_161(cards);

			Define_LOOT_167(cards);

			Define_LOOT_184(cards);

			Define_LOOT_193(cards);

			Define_LOOT_218(cards);

			Define_LOOT_233(cards);

			Define_LOOT_258(cards);

			Define_LOOT_291(cards);

			Define_LOOT_315(cards);

			Define_LOOT_347(cards);

			Define_LOOT_357(cards);

			Define_LOOT_375(cards);

			Define_LOOT_382(cards);

			Define_LOOT_383(cards);

			Define_LOOT_388(cards);

			Define_LOOT_389(cards);

			Define_LOOT_394(cards);

			Define_LOOT_413(cards);

			Define_LOOT_414(cards);

			Define_LOOT_516(cards);

			Define_LOOT_521(cards);

			Define_LOOT_526(cards);

			Define_LOOT_529(cards);

			Define_LOOT_539(cards);

			Define_LOOT_540(cards);

			Define_LOOT_541(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_LOOT_018e(cards);

			Define_LOOT_047e(cards);

			Define_LOOT_054be(cards);

			Define_LOOT_118e(cards);

			Define_LOOT_124e(cards);

			Define_LOOT_134e(cards);

			Define_LOOT_136e(cards);

			Define_LOOT_149e(cards);

			Define_LOOT_152e(cards);

			Define_LOOT_161e(cards);

			Define_LOOT_165e(cards);

			Define_LOOT_167e(cards);

			Define_LOOT_187e(cards);

			Define_LOOT_204e(cards);

			Define_LOOT_214e(cards);

			Define_LOOT_216e(cards);

			Define_LOOT_278e(cards);

			Define_LOOT_278t1e(cards);

			Define_LOOT_278t2e(cards);

			Define_LOOT_278t3e(cards);

			Define_LOOT_278t3e2(cards);

			Define_LOOT_278t4e(cards);

			Define_LOOT_286t3e(cards);

			Define_LOOT_333e(cards);

			Define_LOOT_358e(cards);

			Define_LOOT_412e(cards);

			Define_LOOT_500e(cards);

			Define_LOOT_517e(cards);

			Define_LOOT_517e2(cards);

			Define_LOOT_520e(cards);

			Define_LOOT_526et(cards);

			Define_LOOT_529e(cards);

			Define_LOOT_998le(cards);

			Define_LOOT_069t(cards);

			Define_LOOT_131t1(cards);

			Define_LOOT_150t1(cards);

			Define_LOOT_153t1(cards);

			Define_LOOT_233t(cards);

			Define_LOOT_357l(cards);

			Define_LOOT_526d(cards);

			Define_LOOT_998k(cards);

			Define_LOOT_526t(cards);

			Define_LOOT_541t(cards);

			Define_LOOT_998h(cards);

			Define_LOOT_998j(cards);

			Define_LOOT_998l(cards);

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
