using System;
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

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_DAL_354(cards);

			Define_DAL_355(cards);

			Define_DAL_357(cards);

			Define_DAL_732(cards);

			Define_DAL_799(cards);

			Define_DAL_256(cards);

			Define_DAL_350(cards);

			Define_DAL_351(cards);

			Define_DAL_352(cards);

			Define_DAL_733(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_256t2(cards);

			Define_DAL_354t(cards);

			Define_DAL_357t(cards);

			Define_DAL_733t(cards);

			Define_DAL_256ts(cards);

			Define_DAL_350a(cards);

			Define_DAL_350b(cards);

			Define_DAL_351ts(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_DAL_372(cards);

			Define_DAL_376(cards);

			Define_DAL_379(cards);

			Define_DAL_587(cards);

			Define_DAL_604(cards);

			Define_DAL_371(cards);

			Define_DAL_373(cards);

			Define_DAL_377(cards);

			Define_DAL_378(cards);

			Define_DAL_589(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_379e(cards);

			Define_DAL_378t1(cards);

			Define_DAL_373ts(cards);

			Define_DAL_378ts(cards);

			Define_DAL_379t(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_DAL_163(cards);

			Define_DAL_182(cards);

			Define_DAL_575(cards);

			Define_DAL_576(cards);

			Define_DAL_603(cards);

			Define_DAL_609(cards);

			Define_DAL_177(cards);

			Define_DAL_577(cards);

			Define_DAL_578(cards);

			Define_DAL_608(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_177ts(cards);

			Define_DAL_577ts(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_DAL_146(cards);

			Define_DAL_147(cards);

			Define_DAL_573(cards);

			Define_DAL_581(cards);

			Define_DAL_141(cards);

			Define_DAL_568(cards);

			Define_DAL_570(cards);

			Define_DAL_727(cards);

			Define_DAL_731(cards);

			Define_DAL_571(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_568e(cards);

			Define_DAL_571e(cards);

			Define_DAL_146t(cards);

			Define_DAL_141ts(cards);

			Define_DAL_568ts(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_DAL_030(cards);

			Define_DAL_039(cards);

			Define_DAL_040(cards);

			Define_DAL_413(cards);

			Define_DAL_721(cards);

			Define_DAL_729(cards);

			Define_DAL_011(cards);

			Define_DAL_065(cards);

			Define_DAL_723(cards);

			Define_DAL_724(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_030e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_DAL_415(cards);

			Define_DAL_416(cards);

			Define_DAL_417(cards);

			Define_DAL_714(cards);

			Define_DAL_719(cards);

			Define_DAL_010(cards);

			Define_DAL_366(cards);

			Define_DAL_716(cards);

			Define_DAL_728(cards);

			Define_DAL_720(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_366t1(cards);

			Define_DAL_366t2(cards);

			Define_DAL_366t3(cards);

			Define_DAL_366t4(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_DAL_047(cards);

			Define_DAL_049(cards);

			Define_DAL_052(cards);

			Define_DAL_431(cards);

			Define_DAL_433(cards);

			Define_DAL_726(cards);

			Define_DAL_009(cards);

			Define_DAL_071(cards);

			Define_DAL_432(cards);

			Define_DAL_710(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_710e(cards);

			Define_DAL_431t(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_DAL_185(cards);

			Define_DAL_422(cards);

			Define_DAL_561(cards);

			Define_DAL_563(cards);

			Define_DAL_606(cards);

			Define_DAL_607(cards);

			Define_DAL_007(cards);

			Define_DAL_173(cards);

			Define_DAL_602(cards);

			Define_DAL_605(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_605e(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_DAL_060(cards);

			Define_DAL_064(cards);

			Define_DAL_070(cards);

			Define_DAL_759(cards);

			Define_DAL_770(cards);

			Define_DAL_008(cards);

			Define_DAL_059(cards);

			Define_DAL_062(cards);

			Define_DAL_769(cards);

			Define_DAL_063(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_062e(cards);

			Define_DAL_070e(cards);

			Define_DAL_742e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_DAL_058(cards);

			Define_DAL_077(cards);

			Define_DAL_078(cards);

			Define_DAL_081(cards);

			Define_DAL_085(cards);

			Define_DAL_086(cards);

			Define_DAL_087(cards);

			Define_DAL_088(cards);

			Define_DAL_089(cards);

			Define_DAL_090(cards);

			Define_DAL_092(cards);

			Define_DAL_095(cards);

			Define_DAL_096(cards);

			Define_DAL_400(cards);

			Define_DAL_434(cards);

			Define_DAL_538(cards);

			Define_DAL_539(cards);

			Define_DAL_544(cards);

			Define_DAL_546(cards);

			Define_DAL_548(cards);

			Define_DAL_550(cards);

			Define_DAL_551(cards);

			Define_DAL_553(cards);

			Define_DAL_554(cards);

			Define_DAL_558(cards);

			Define_DAL_560(cards);

			Define_DAL_565(cards);

			Define_DAL_566(cards);

			Define_DAL_582(cards);

			Define_DAL_592(cards);

			Define_DAL_735(cards);

			Define_DAL_736(cards);

			Define_DAL_742(cards);

			Define_DAL_743(cards);

			Define_DAL_744(cards);

			Define_DAL_747(cards);

			Define_DAL_748(cards);

			Define_DAL_749(cards);

			Define_DAL_751(cards);

			Define_DAL_752(cards);

			Define_DAL_760(cards);

			Define_DAL_771(cards);

			Define_DAL_773(cards);

			Define_DAL_774(cards);

			Define_DAL_775(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DAL_011e(cards);

			Define_DAL_052e(cards);

			Define_DAL_077e(cards);

			Define_DAL_081e(cards);

			Define_DAL_086e(cards);

			Define_DAL_095e(cards);

			Define_DAL_147e(cards);

			Define_DAL_351e(cards);

			Define_DAL_548e(cards);

			Define_DAL_560e2(cards);

			Define_DAL_561e(cards);

			Define_DAL_563e(cards);

			Define_DAL_570e(cards);

			Define_DAL_576e(cards);

			Define_DAL_589e(cards);

			Define_DAL_607e(cards);

			Define_DAL_714e(cards);

			Define_DAL_726e(cards);

			Define_DAL_727e(cards);

			Define_DAL_739e(cards);

			Define_DAL_744e(cards);

			Define_DAL_752e(cards);

			Define_DAL_752e2(cards);

			Define_DAL_773e(cards);

			Define_DAL_087t(cards);

			Define_DAL_088t2(cards);

			Define_DAL_554t(cards);

			Define_DAL_566t(cards);

			Define_DAL_582t2(cards);

			Define_DAL_613(cards);

			Define_DAL_614(cards);

			Define_DAL_615(cards);

			Define_DAL_739(cards);

			Define_DAL_741(cards);

			Define_DAL_743t(cards);

			Define_DAL_747t(cards);

			Define_DAL_751t(cards);

			Define_DAL_582t(cards);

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
