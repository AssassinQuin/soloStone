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
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public static partial class IcecrownCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_ICC_481(cards);

			Define_ICC_827(cards);

			Define_ICC_828(cards);

			Define_ICC_829(cards);

			Define_ICC_830(cards);

			Define_ICC_831(cards);

			Define_ICC_832(cards);

			Define_ICC_833(cards);

			Define_ICC_834(cards);

		}

		private static void HeroPowers(Dictionary<string, CardDef> cards)
		{
			Define_ICC_481p(cards);

			Define_ICC_827p(cards);

			Define_ICC_828p(cards);

			Define_ICC_829p(cards);

			Define_ICC_830p(cards);

			Define_ICC_831p(cards);

			Define_ICC_832p(cards);

			Define_ICC_833h(cards);

			Define_ICC_834h(cards);

		}

		private static void DeathknightNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_314t2(cards);


			Define_ICC_314t3(cards);

			Define_ICC_314t4(cards);

			Define_ICC_314t5(cards);

			Define_ICC_314t6(cards);

			Define_ICC_314t7(cards);

			Define_ICC_314t8(cards);

			Define_ICC_314t1(cards);

		}

		private static void Druid(Dictionary<string, CardDef> cards)
		{
			Define_ICC_047(cards);

			Define_ICC_051(cards);

			Define_ICC_807(cards);

			Define_ICC_808(cards);

			Define_ICC_835(cards);

			Define_ICC_050(cards);

			Define_ICC_054(cards);

			Define_ICC_079(cards);

			Define_ICC_085(cards);

		}

		private static void DruidNonCollect(Dictionary<string, CardDef> cards)
		{
			Define_ICC_047e(cards);

			Define_ICC_079e(cards);

			Define_ICC_808e(cards);

			Define_ICC_047t(cards);

			Define_ICC_047t2(cards);

			Define_ICC_051t(cards);

			Define_ICC_051t2(cards);

			Define_ICC_051t3(cards);

			Define_ICC_085t(cards);

			Define_ICC_832t3(cards);

			Define_ICC_832t4(cards);

			Define_ICC_047a(cards);

			Define_ICC_047b(cards);

			Define_ICC_051a(cards);

			Define_ICC_051b(cards);

			Define_ICC_832a(cards);

			Define_ICC_832b(cards);

			Define_ICC_832pa(cards);

			Define_ICC_832pb(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_ICC_021(cards);

			Define_ICC_204(cards);

			Define_ICC_243(cards);

			Define_ICC_415(cards);

			Define_ICC_419(cards);

			Define_ICC_825(cards);

			Define_ICC_049(cards);

			Define_ICC_052(cards);

			Define_ICC_200(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_828e(cards);

			Define_ICC_828t(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_ICC_068(cards);

			Define_ICC_069(cards);

			Define_ICC_083(cards);

			Define_ICC_252(cards);

			Define_ICC_838(cards);

			Define_ICC_082(cards);

			Define_ICC_086(cards);

			Define_ICC_823(cards);

			Define_ICC_836(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_833t(cards);

			Define_ICC_838t(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_ICC_034(cards);

			Define_ICC_038(cards);

			Define_ICC_245(cards);

			Define_ICC_801(cards);

			Define_ICC_820(cards);

			Define_ICC_858(cards);

			Define_ICC_039(cards);

			Define_ICC_244(cards);

			Define_ICC_071(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_071e(cards);

			Define_ICC_244e(cards);

			Define_ICC_858e(cards);

			Define_ICC_829t2(cards);

			Define_ICC_829t3(cards);

			Define_ICC_829t4(cards);

			Define_ICC_829t5(cards);

			Define_ICC_829t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_ICC_210(cards);

			Define_ICC_212(cards);

			Define_ICC_214(cards);

			Define_ICC_215(cards);

			Define_ICC_207(cards);

			Define_ICC_213(cards);

			Define_ICC_235(cards);

			Define_ICC_802(cards);

			Define_ICC_849(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_210e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_ICC_065(cards);

			Define_ICC_240(cards);

			Define_ICC_809(cards);

			Define_ICC_811(cards);

			Define_ICC_910(cards);

			Define_ICC_201(cards);

			Define_ICC_221(cards);

			Define_ICC_233(cards);

			Define_ICC_850(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_018e(cards);

			Define_ICC_221e(cards);

			Define_ICC_240e(cards);

			Define_ICC_809e(cards);

			Define_ICC_827e(cards);

			Define_ICC_827e3(cards);

			Define_ICC_850e(cards);

			Define_ICC_827t(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_ICC_058(cards);

			Define_ICC_081(cards);

			Define_ICC_088(cards);

			Define_ICC_090(cards);

			Define_ICC_289(cards);

			Define_ICC_056(cards);

			Define_ICC_078(cards);

			Define_ICC_089(cards);

			Define_ICC_236(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_ICC_075(cards);

			Define_ICC_218(cards);

			Define_ICC_407(cards);

			Define_ICC_841(cards);

			Define_ICC_903(cards);

			Define_ICC_041(cards);

			Define_ICC_055(cards);

			Define_ICC_206(cards);

			Define_ICC_469(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_ICC_062(cards);

			Define_ICC_238(cards);

			Define_ICC_405(cards);

			Define_ICC_408(cards);

			Define_ICC_450(cards);

			Define_ICC_091(cards);

			Define_ICC_281(cards);

			Define_ICC_837(cards);

			Define_ICC_064(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_834w(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_ICC_018(cards);

			Define_ICC_019(cards);

			Define_ICC_023(cards);

			Define_ICC_025(cards);

			Define_ICC_026(cards);

			Define_ICC_027(cards);

			Define_ICC_028(cards);

			Define_ICC_029(cards);

			Define_ICC_031(cards);

			Define_ICC_032(cards);

			Define_ICC_067(cards);

			Define_ICC_092(cards);

			Define_ICC_093(cards);
			Define_ICC_094(cards);

			Define_ICC_096(cards);

			Define_ICC_097(cards);

			Define_ICC_098(cards);

			Define_ICC_099(cards);

			Define_ICC_220(cards);

			Define_ICC_257(cards);

			Define_ICC_314(cards);

			Define_ICC_466(cards);

			Define_ICC_467(cards);

			Define_ICC_468(cards);

			Define_ICC_700(cards);

			Define_ICC_701(cards);

			Define_ICC_702(cards);

			Define_ICC_705(cards);

			Define_ICC_706(cards);

			Define_ICC_810(cards);

			Define_ICC_812(cards);

			Define_ICC_851(cards);

			Define_ICC_852(cards);

			Define_ICC_853(cards);

			Define_ICC_854(cards);

			Define_ICC_855(cards);

			Define_ICC_856(cards);

			Define_ICC_900(cards);

			Define_ICC_901(cards);

			Define_ICC_902(cards);

			Define_ICC_904(cards);

			Define_ICC_905(cards);

			Define_ICC_911(cards);

			Define_ICC_912(cards);

			Define_ICC_913(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ICC_028e(cards);

			Define_ICC_029e(cards);

			Define_ICC_031e(cards);

			Define_ICC_039e(cards);

			Define_ICC_049e(cards);

			Define_ICC_056e(cards);

			Define_ICC_092e(cards);

			Define_ICC_093e(cards);

			Define_ICC_094e(cards);

			Define_ICC_096e(cards);

			Define_ICC_097e(cards);

			Define_ICC_235e(cards);

			Define_ICC_257e(cards);

			Define_ICC_314t1e(cards);

			Define_ICC_314t7e(cards);

			Define_ICC_450e(cards);

			Define_ICC_467e(cards);

			Define_ICC_483e(cards);

			Define_ICC_705e(cards);

			Define_ICC_807e(cards);

			Define_ICC_810e(cards);

			Define_ICC_832e(cards);

			Define_ICC_833e(cards);

			Define_ICC_833e2(cards);

			Define_ICC_837e(cards);

			Define_ICC_841e(cards);

			Define_ICC_849e(cards);

			Define_ICC_851e(cards);

			Define_ICC_852e(cards);

			Define_ICC_903t(cards);

			Define_ICC_904e(cards);

			Define_ICC_019t(cards);

			Define_ICC_025t(cards);

			Define_ICC_026t(cards);

			Define_ICC_800h3t(cards);

			Define_ICC_900t(cards);

		}

		public static void AddAll(Dictionary<string, CardDef> cards)
		{
			Heroes(cards);
			HeroPowers(cards);
			DeathknightNonCollect(cards);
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
			Warlock(cards);
			Warrior(cards);
			WarriorNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
