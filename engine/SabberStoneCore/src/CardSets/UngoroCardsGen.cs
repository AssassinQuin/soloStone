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
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class UngoroCardsGen
	{
		private static ISimpleTask ReturnPyros(string nextForm) => ComplexTask.Create(
			// Cheat Death may already have returned the original with its own discount.
			new ConditionTask(EntityType.SOURCE, new SelfCondition(p => p.Zone?.Type is Zone.GRAVEYARD or Zone.PLAY)),
			new FlagTask(true, new MoveToSetaside(EntityType.SOURCE)),
			new AddCardTo(nextForm, EntityType.HAND));

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_UNG_917t1(cards);

			Define_UNG_934t2(cards);

		}

		private static void Druid(Dictionary<string, CardDef> cards)
		{
			Define_UNG_078(cards);

			Define_UNG_086(cards);

			Define_UNG_100(cards);

			Define_UNG_101(cards);

			Define_UNG_109(cards);

			Define_UNG_852(cards);

			Define_UNG_103(cards);

			Define_UNG_108(cards);

			Define_UNG_111(cards);

			Define_UNG_116(cards);

		}

		private static void DruidNonCollect(Dictionary<string, CardDef> cards)
		{
			Define_UNG_108e(cards);

			Define_UNG_116te(cards);

			Define_UNG_101t(cards);

			Define_UNG_101t2(cards);

			Define_UNG_101t3(cards);

			Define_UNG_111t1(cards);

			Define_UNG_116t(cards);

			Define_UNG_101a(cards);

			Define_UNG_101b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_UNG_800(cards);

			Define_UNG_912(cards);

			Define_UNG_913(cards);

			Define_UNG_914(cards);

			Define_UNG_915(cards);

			Define_UNG_919(cards);

			Define_UNG_910(cards);

			Define_UNG_916(cards);

			Define_UNG_917(cards);

			Define_UNG_920(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_916e(cards);

			Define_UNG_917e(cards);

			Define_UNG_914t1(cards);

			Define_UNG_920t1(cards);

			Define_UNG_920t2(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_UNG_020(cards);

			Define_UNG_021(cards);

			Define_UNG_027(cards);

			Define_UNG_846(cards);

			Define_UNG_018(cards);

			Define_UNG_024(cards);

			Define_UNG_028(cards);

			Define_UNG_941(cards);

			Define_UNG_948(cards);

			Define_UNG_955(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_028e(cards);

			Define_UNG_941e(cards);

			Define_UNG_027t2(cards);

			Define_UNG_027t4(cards);

			Define_UNG_028t(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_UNG_011(cards);

			Define_UNG_015(cards);

			Define_UNG_953(cards);

			Define_UNG_962(cards);

			Define_UNG_004(cards);

			Define_UNG_952(cards);

			Define_UNG_954(cards);

			Define_UNG_960(cards);

			Define_UNG_961(cards);

			Define_UNG_950(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_004e(cards);

			Define_UNG_015e(cards);

			Define_UNG_952e(cards);

			Define_UNG_953e(cards);

			Define_UNG_954t1(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_UNG_022(cards);

			Define_UNG_032(cards);

			Define_UNG_034(cards);

			Define_UNG_035(cards);

			Define_UNG_037(cards);

			Define_UNG_963(cards);

			Define_UNG_029(cards);

			Define_UNG_030(cards);

			Define_UNG_854(cards);

			Define_UNG_940(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_022e(cards);

			Define_UNG_037e(cards);

			Define_UNG_940t8(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_UNG_058(cards);

			Define_UNG_063(cards);

			Define_UNG_064(cards);

			Define_UNG_065(cards);

			Define_UNG_057(cards);

			Define_UNG_060(cards);

			Define_UNG_067(cards);

			Define_UNG_823(cards);

			Define_UNG_856(cards);

			Define_UNG_061(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_063e(cards);

			Define_UNG_065t(cards);

			Define_UNG_057t1(cards);

			Define_UNG_067t1(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_UNG_019(cards);

			Define_UNG_201(cards);

			Define_UNG_202(cards);

			Define_UNG_208(cards);

			Define_UNG_211(cards);

			Define_UNG_938(cards);

			Define_UNG_025(cards);

			Define_UNG_817(cards);

			Define_UNG_942(cards);

			Define_UNG_956(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_956e(cards);

			Define_UNG_208t(cards);

			Define_UNG_211aa(cards);

			Define_UNG_942t(cards);

			Define_UNG_211a(cards);

			Define_UNG_211b(cards);

			Define_UNG_211c(cards);

			Define_UNG_211d(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_UNG_047(cards);

			Define_UNG_049(cards);

			Define_UNG_830(cards);

			Define_UNG_833(cards);

			Define_UNG_835(cards);

			Define_UNG_836(cards);

			Define_UNG_829(cards);

			Define_UNG_831(cards);

			Define_UNG_832(cards);

			Define_UNG_834(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_831e(cards);

			Define_UNG_836e(cards);

			Define_UNG_829t2(cards);

			Define_UNG_829t3(cards);

			Define_UNG_834t1(cards);

			Define_UNG_829t1(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_UNG_838(cards);

			Define_UNG_925(cards);

			Define_UNG_926(cards);

			Define_UNG_933(cards);

			Define_UNG_957(cards);

			Define_UNG_922(cards);

			Define_UNG_923(cards);

			Define_UNG_927(cards);

			Define_UNG_934(cards);

			Define_UNG_929(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_929e(cards);

			Define_UNG_957t1(cards);

			Define_UNG_922t1(cards);

			Define_UNG_934t1(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_UNG_001(cards);

			Define_UNG_002(cards);

			Define_UNG_009(cards);

			Define_UNG_010(cards);

			Define_UNG_070(cards);

			Define_UNG_071(cards);

			Define_UNG_072(cards);

			Define_UNG_073(cards);

			Define_UNG_075(cards);

			Define_UNG_076(cards);

			Define_UNG_079(cards);

			Define_UNG_082(cards);

			Define_UNG_083(cards);

			Define_UNG_084(cards);

			Define_UNG_085(cards);

			Define_UNG_087(cards);

			Define_UNG_088(cards);

			Define_UNG_089(cards);

			Define_UNG_099(cards);

			Define_UNG_113(cards);

			Define_UNG_205(cards);

			Define_UNG_801(cards);

			Define_UNG_803(cards);

			Define_UNG_806(cards);

			Define_UNG_807(cards);

			Define_UNG_808(cards);

			Define_UNG_809(cards);

			Define_UNG_810(cards);

			Define_UNG_812(cards);

			Define_UNG_813(cards);

			Define_UNG_814(cards);

			Define_UNG_816(cards);

			Define_UNG_818(cards);

			Define_UNG_840(cards);

			Define_UNG_843(cards);

			Define_UNG_844(cards);

			Define_UNG_845(cards);

			Define_UNG_847(cards);

			Define_UNG_848(cards);

			Define_UNG_851(cards);

			Define_UNG_900(cards);

			Define_UNG_907(cards);

			Define_UNG_928(cards);

			Define_UNG_937(cards);

			Define_UNG_946(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_UNG_067t1e(cards);

			Define_UNG_067t1e2(cards);

			Define_UNG_070e(cards);

			Define_UNG_073e(cards);

			Define_UNG_113e(cards);

			Define_UNG_202e(cards);

			Define_UNG_807e(cards);

			Define_UNG_823e(cards);

			Define_UNG_823ed(cards);

			Define_UNG_832e(cards);

			Define_UNG_907e(cards);

			Define_UNG_999t10e(cards);

			Define_UNG_999t13e(cards);

			Define_UNG_999t14e(cards);

			Define_UNG_999t2e(cards);

			Define_UNG_999t3e(cards);

			Define_UNG_999t4e(cards);

			Define_UNG_999t5e(cards);

			Define_UNG_999t6e(cards);

			Define_UNG_999t7e(cards);

			Define_UNG_999t8e(cards);

			Define_ICC_828t2(cards);

			Define_ICC_828t3(cards);

			Define_UNG_076t1(cards);

			Define_UNG_083t1(cards);

			Define_UNG_201t(cards);

			Define_UNG_809t1(cards);

			Define_UNG_999t2t1(cards);

			Define_UNG_851t1(cards);

			Define_UNG_999t10(cards);

			Define_UNG_999t13(cards);

			Define_UNG_999t14(cards);

			Define_UNG_999t2(cards);

			Define_UNG_999t3(cards);

			Define_UNG_999t4(cards);

			Define_UNG_999t5(cards);

			Define_UNG_999t6(cards);

			Define_UNG_999t7(cards);

			Define_UNG_999t8(cards);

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
