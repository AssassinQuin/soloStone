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
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;

// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class GangsCardsGen
	{
		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_CFM_308(cards);

			Define_CFM_343(cards);

			Define_CFM_617(cards);

			Define_CFM_816(cards);

			Define_CFM_602(cards);

			Define_CFM_614(cards);

			Define_CFM_616(cards);

			Define_CFM_713(cards);

			Define_CFM_811(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_308a(cards);

			Define_CFM_308b(cards);

			Define_CFM_602a(cards);

			Define_CFM_602b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_CFM_315(cards);

			Define_CFM_316(cards);

			Define_CFM_333(cards);

			Define_CFM_335(cards);

			Define_CFM_336(cards);

			Define_CFM_338(cards);

			Define_CFM_026(cards);

			Define_CFM_334(cards);

			Define_CFM_337(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_026e(cards);

			Define_CFM_338e(cards);

			Define_CFM_315t(cards);

			Define_CFM_316t(cards);

			Define_CFM_337t(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_CFM_066(cards);

			Define_CFM_660(cards);

			Define_CFM_671(cards);

			Define_CFM_687(cards);

			Define_CFM_760(cards);

			Define_CFM_021(cards);

			Define_CFM_065(cards);

			Define_CFM_620(cards);

			Define_CFM_623(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_687e(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_CFM_062(cards);

			Define_CFM_639(cards);

			Define_CFM_650(cards);

			Define_CFM_753(cards);

			Define_CFM_759(cards);

			Define_CFM_815(cards);

			Define_CFM_305(cards);

			Define_CFM_800(cards);

			Define_CFM_905(cards);
		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_305e(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_CFM_020(cards);

			Define_CFM_605(cards);

			Define_CFM_606(cards);

			Define_CFM_626(cards);

			Define_CFM_657(cards);

			Define_CFM_603(cards);

			Define_CFM_604(cards);

			Define_CFM_661(cards);

			Define_CFM_662(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_603e(cards);

			Define_CFM_661e(cards);

			Define_CFM_606t(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_CFM_342(cards);

			Define_CFM_634(cards);

			Define_CFM_636(cards);

			Define_CFM_691(cards);

			Define_CFM_693(cards);

			Define_CFM_694(cards);

			Define_CFM_781(cards);

			Define_CFM_630(cards);

			Define_CFM_690(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_342e(cards);

			Define_CFM_694e(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_CFM_061(cards);

			Define_CFM_312(cards);

			Define_CFM_324(cards);

			Define_CFM_697(cards);

			Define_CFM_310(cards);

			Define_CFM_313(cards);

			Define_CFM_696(cards);

			Define_CFM_707(cards);

			Define_CFM_717(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_310t(cards);

			Define_CFM_324t(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_CFM_610(cards);

			Define_CFM_663(cards);

			Define_CFM_699(cards);

			Define_CFM_750(cards);

			Define_CFM_751(cards);

			Define_CFM_900(cards);

			Define_CFM_094(cards);

			Define_CFM_608(cards);

			Define_CFM_611(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_CFM_300(cards);

			Define_CFM_643(cards);

			Define_CFM_754(cards);

			Define_CFM_755(cards);

			Define_CFM_756(cards);

			Define_CFM_716(cards);

			Define_CFM_752(cards);

			Define_CFM_940(cards);

			Define_CFM_631(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_643e(cards);

			Define_CFM_643e2(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_CFM_025(cards);

			Define_CFM_039(cards);

			Define_CFM_060(cards);

			Define_CFM_063(cards);

			Define_CFM_064(cards);

			Define_CFM_067(cards);

			Define_CFM_095(cards);

			Define_CFM_120(cards);

			Define_CFM_321(cards);

			Define_CFM_325(cards);

			Define_CFM_328(cards);

			Define_CFM_341(cards);

			Define_CFM_344(cards);

			Define_CFM_609(cards);

			Define_CFM_619(cards);

			Define_CFM_621(cards);

			Define_CFM_637(cards);

			Define_CFM_646(cards);

			Define_CFM_647(cards);

			Define_CFM_648(cards);

			Define_CFM_649(cards);

			Define_CFM_651(cards);

			Define_CFM_652(cards);

			Define_CFM_653(cards);

			Define_CFM_654(cards);

			Define_CFM_655(cards);

			Define_CFM_656(cards);

			Define_CFM_658(cards);

			Define_CFM_659(cards);

			Define_CFM_665(cards);

			Define_CFM_666(cards);

			Define_CFM_667(cards);

			Define_CFM_668(cards);

			Define_CFM_669(cards);

			Define_CFM_670(cards);

			Define_CFM_672(cards);

			Define_CFM_685(cards);

			Define_CFM_688(cards);

			Define_CFM_715(cards);

			Define_CFM_790(cards);

			Define_CFM_806(cards);

			Define_CFM_807(cards);

			Define_CFM_808(cards);

			Define_CFM_809(cards);

			Define_CFM_810(cards);

			Define_CFM_851(cards);

			Define_CFM_852(cards);

			Define_CFM_853(cards);

			Define_CFM_854(cards);

			Define_CFM_855(cards);

			Define_CFM_902(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_CFM_020e(cards);

			Define_CFM_060e(cards);

			Define_CFM_063e(cards);

			Define_CFM_064e(cards);

			Define_CFM_325e(cards);

			Define_CFM_334e(cards);

			Define_CFM_336e(cards);

			Define_CFM_610e(cards);

			Define_CFM_611e(cards);

			Define_CFM_611e2(cards);

			Define_CFM_614e(cards);

			Define_CFM_617e(cards);

			Define_CFM_621e(cards);

			Define_CFM_621e2(cards);

			Define_CFM_621e3(cards);

			Define_CFM_626e(cards);

			Define_CFM_631e(cards);

			Define_CFM_639e(cards);

			Define_CFM_650e(cards);

			Define_CFM_651e(cards);

			Define_CFM_658e(cards);

			Define_CFM_671e(cards);

			Define_CFM_685e(cards);

			Define_CFM_699e(cards);

			Define_CFM_752e(cards);

			Define_CFM_753e(cards);

			Define_CFM_754e(cards);

			Define_CFM_755e(cards);

			Define_CFM_816e(cards);

			Define_CFM_851e(cards);

			Define_CFM_853e(cards);

			Define_TB_BossRumble001hpe(cards);

			Define_TB_HealthAttackSwap_Ench(cards);

			Define_CFM_621_m2(cards);

			Define_CFM_621_m3(cards);

			Define_CFM_621_m4(cards);

			Define_CFM_621_m5(cards);

			Define_CFM_648t(cards);

			Define_CFM_668t(cards);

			Define_CFM_668t2(cards);

			Define_CFM_712_t01(cards);

			Define_CFM_712_t02(cards);

			Define_CFM_712_t03(cards);

			Define_CFM_712_t04(cards);

			Define_CFM_712_t05(cards);

			Define_CFM_712_t06(cards);

			Define_CFM_712_t07(cards);

			Define_CFM_712_t08(cards);

			Define_CFM_712_t09(cards);

			Define_CFM_712_t10(cards);

			Define_CFM_712_t11(cards);

			Define_CFM_712_t12(cards);

			Define_CFM_712_t13(cards);

			Define_CFM_712_t14(cards);

			Define_CFM_712_t15(cards);

			Define_CFM_712_t16(cards);

			Define_CFM_712_t17(cards);

			Define_CFM_712_t18(cards);

			Define_CFM_712_t19(cards);

			Define_CFM_712_t20(cards);

			Define_CFM_712_t21(cards);

			Define_CFM_712_t22(cards);

			Define_CFM_712_t23(cards);

			Define_CFM_712_t24(cards);

			Define_CFM_712_t25(cards);

			Define_CFM_712_t26(cards);

			Define_CFM_712_t27(cards);

			Define_CFM_712_t28(cards);

			Define_CFM_712_t29(cards);

			Define_CFM_712_t30(cards);

			Define_CFM_621t(cards);

			Define_CFM_621t10(cards);

			Define_CFM_621t11(cards);

			Define_CFM_621t12(cards);

			Define_CFM_621t13(cards);

			Define_CFM_621t14(cards);

			Define_CFM_621t15(cards);

			Define_CFM_621t16(cards);

			Define_CFM_621t17(cards);

			Define_CFM_621t18(cards);

			Define_CFM_621t19(cards);

			Define_CFM_621t2(cards);

			Define_CFM_621t20(cards);

			Define_CFM_621t21(cards);

			Define_CFM_621t22(cards);

			Define_CFM_621t23(cards);

			Define_CFM_621t24(cards);

			Define_CFM_621t25(cards);

			Define_CFM_621t26(cards);

			Define_CFM_621t27(cards);

			Define_CFM_621t28(cards);

			Define_CFM_621t29(cards);

			Define_CFM_621t3(cards);

			Define_CFM_621t30(cards);

			Define_CFM_621t31(cards);

			Define_CFM_621t32(cards);

			Define_CFM_621t33(cards);

			Define_CFM_621t37(cards);

			Define_CFM_621t38(cards);

			Define_CFM_621t39(cards);

			Define_CFM_621t4(cards);

			Define_CFM_621t5(cards);

			Define_CFM_621t6(cards);

			Define_CFM_621t8(cards);

			Define_CFM_621t9(cards);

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
			Warrior(cards);
			WarriorNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
