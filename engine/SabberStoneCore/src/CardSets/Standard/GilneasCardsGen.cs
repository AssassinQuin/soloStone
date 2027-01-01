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
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class GilneasCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_GIL_504(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_GIL_504h(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_GIL_188(cards);

			Define_GIL_507(cards);

			Define_GIL_658(cards);

			Define_GIL_800(cards);

			Define_GIL_833(cards);

			Define_GIL_553(cards);

			Define_GIL_571(cards);

			Define_GIL_637(cards);

			Define_GIL_663(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_188t(cards);

			Define_GIL_188t2(cards);

			Define_GIL_188t3(cards);

			Define_GIL_553t(cards);

			Define_GIL_663t(cards);

			Define_GIL_188a(cards);

			Define_GIL_188b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_GIL_128(cards);

			Define_GIL_200(cards);

			Define_GIL_562(cards);

			Define_GIL_607(cards);

			Define_GIL_607t(cards);

			Define_GIL_650(cards);

			Define_GIL_905(cards);

			Define_GIL_518(cards);

			Define_GIL_577(cards);

			Define_GIL_828(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_200t(cards);

			Define_GIL_577t(cards);

			Define_ICC_828t5(cards);

			Define_ICC_828t6(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_GIL_116(cards);

			Define_GIL_549(cards);

			Define_GIL_640(cards);

			Define_GIL_645(cards);

			Define_GIL_664(cards);

			Define_GIL_691(cards);

			Define_GIL_147(cards);

			Define_GIL_548(cards);

			Define_GIL_801(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_GIL_545(cards);

			Define_GIL_634(cards);

			Define_GIL_635(cards);

			Define_GIL_685(cards);

			Define_GIL_694(cards);

			Define_GIL_817(cards);

			Define_GIL_145(cards);

			Define_GIL_203(cards);

			Define_GIL_903(cards);

			Define_GIL_596(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_145e(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_GIL_142(cards);

			Define_GIL_156(cards);

			Define_GIL_190(cards);

			Define_GIL_805(cards);

			Define_GIL_835(cards);

			Define_GIL_840(cards);

			Define_GIL_134(cards);

			Define_GIL_661(cards);

			Define_GIL_813(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_840e(cards);

			Define_GIL_190t(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_GIL_510(cards);

			Define_GIL_557(cards);

			Define_GIL_598(cards);

			Define_GIL_677(cards);

			Define_GIL_827(cards);

			Define_GIL_902(cards);

			Define_GIL_506(cards);

			Define_GIL_687(cards);

			Define_GIL_696(cards);

			Define_GIL_672(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_GIL_531(cards);

			Define_GIL_583(cards);

			Define_GIL_678(cards);

			Define_GIL_807(cards);

			Define_GIL_820(cards);

			Define_GIL_586(cards);

			Define_GIL_600(cards);

			Define_GIL_836(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_GIL_508(cards);

			Define_GIL_515(cards);

			Define_GIL_565(cards);

			Define_GIL_608(cards);

			Define_GIL_618(cards);

			Define_GIL_693(cards);

			Define_GIL_825(cards);

			Define_GIL_191(cards);

			Define_GIL_543(cards);

			Define_GIL_665(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_608e(cards);

			Define_GIL_191t(cards);

			Define_GIL_508t(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_GIL_113(cards);

			Define_GIL_152(cards);

			Define_GIL_155(cards);

			Define_GIL_547(cards);

			Define_GIL_580(cards);

			Define_GIL_655(cards);

			Define_GIL_803(cards);

			Define_GIL_537(cards);

			Define_GIL_654(cards);

			Define_GIL_653(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_803e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_GIL_117(cards);

			Define_GIL_118(cards);

			Define_GIL_119(cards);

			Define_GIL_120(cards);

			Define_GIL_121(cards);

			Define_GIL_124(cards);

			Define_GIL_125(cards);

			Define_GIL_143(cards);

			Define_GIL_198(cards);

			Define_GIL_201(cards);

			Define_GIL_202(cards);

			Define_GIL_207(cards);

			Define_GIL_212(cards);

			Define_GIL_213(cards);

			Define_GIL_513(cards);

			Define_GIL_526(cards);

			Define_GIL_527(cards);

			Define_GIL_528(cards);

			Define_GIL_529(cards);

			Define_GIL_534(cards);

			Define_GIL_558(cards);

			Define_GIL_561(cards);

			Define_GIL_578(cards);

			Define_GIL_581(cards);

			Define_GIL_584(cards);

			Define_GIL_601(cards);

			Define_GIL_614(cards);

			Define_GIL_616(cards);

			Define_GIL_620(cards);

			Define_GIL_622(cards);

			Define_GIL_623(cards);

			Define_GIL_624(cards);

			Define_GIL_646(cards);

			Define_GIL_648(cards);

			Define_GIL_667(cards);

			Define_GIL_680(cards);

			Define_GIL_681(cards);

			Define_GIL_682(cards);

			Define_GIL_683(cards);

			Define_GIL_809(cards);

			Define_GIL_815(cards);

			Define_GIL_816(cards);

			Define_GIL_819(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_GIL_000(cards);

			Define_GIL_119e(cards);

			Define_GIL_125e(cards);

			Define_GIL_128e(cards);

			Define_GIL_130e(cards);

			Define_GIL_142e(cards);

			Define_GIL_155e(cards);

			Define_GIL_200e(cards);

			Define_GIL_203e(cards);

			Define_GIL_507e(cards);

			Define_GIL_510e(cards);

			Define_GIL_513e(cards);

			Define_GIL_515e(cards);

			Define_GIL_526e(cards);

			Define_GIL_534t(cards);

			Define_GIL_547e(cards);

			Define_GIL_583e(cards);

			Define_GIL_586e(cards);

			Define_GIL_596e(cards);

			Define_GIL_601e(cards);

			Define_GIL_607e(cards);

			Define_GIL_614e1(cards);

			Define_GIL_614e2(cards);

			Define_GIL_620e(cards);

			Define_GIL_623e(cards);

			Define_GIL_624e(cards);

			Define_GIL_640e(cards);

			Define_GIL_650e(cards);

			Define_GIL_653e(cards);

			Define_GIL_655e(cards);

			Define_GIL_658e(cards);

			Define_GIL_665e(cards);

			Define_GIL_672e(cards);

			Define_GIL_692e(cards);

			Define_GIL_800e2(cards);

			Define_GIL_828e(cards);

			Define_GIL_837e(cards);

			Define_GIL_902e(cards);

			Define_GIL_905e(cards);

			Define_GIL_201t(cards);

			Define_GIL_202t(cards);

			Define_GIL_528t(cards);

			Define_GIL_529t(cards);

			Define_GIL_616t(cards);

			Define_GIL_616t2(cards);

			Define_GIL_682t(cards);

			Define_GIL_683t(cards);

			Define_ICC_828t7(cards);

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
			Paladin(cards);
			PaladinNonCollect(cards);
			Priest(cards);
			PriestNonCollect(cards);
			Rogue(cards);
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
