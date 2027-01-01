using System.Collections.Generic;
using SabberStoneCore.Actions;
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

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DragonsCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_DRG_600(cards);

			Define_DRG_600t2(cards);

			Define_DRG_600t3(cards);

			Define_DRG_610(cards);

			Define_DRG_610t2(cards);

			Define_DRG_610t3(cards);

			Define_DRG_620(cards);

			Define_DRG_620t2(cards);

			Define_DRG_620t3(cards);

			Define_DRG_650(cards);

			Define_DRG_650t2(cards);

			Define_DRG_650t3(cards);

			Define_DRG_660(cards);

			Define_DRG_660t2(cards);

			Define_DRG_660t3(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_DRG_238p(cards);

			Define_DRG_238p2(cards);

			Define_DRG_238p3(cards);

			Define_DRG_238p4(cards);

			Define_DRG_238p5(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_DRG_312(cards);

			Define_DRG_313(cards);

			Define_DRG_319(cards);

			Define_DRG_320(cards);

			Define_DRG_051(cards);

			Define_DRG_311(cards);

			Define_DRG_314(cards);

			Define_DRG_315(cards);

			Define_DRG_317(cards);

			Define_DRG_318(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_315e(cards);

			Define_DRG_315e2(cards);

			Define_DRG_311t(cards);

			Define_DRG_311a(cards);

			Define_DRG_311b(cards);

			Define_DRG_320t(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_DRG_010(cards);

			Define_DRG_095(cards);

			Define_DRG_252(cards);

			Define_DRG_253(cards);

			Define_DRG_254(cards);

			Define_DRG_256(cards);

			Define_DRG_006(cards);

			Define_DRG_251(cards);

			Define_DRG_255(cards);

			Define_DRG_007(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_095e(cards);

			Define_DRG_251t(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_DRG_102(cards);

			Define_DRG_104(cards);

			Define_DRG_107(cards);

			Define_DRG_109(cards);

			Define_DRG_270(cards);

			Define_DRG_322(cards);

			Define_DRG_106(cards);

			Define_DRG_321(cards);

			Define_DRG_323(cards);

			Define_DRG_324(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_322e(cards);

			Define_DRG_104t2(cards);

			Define_DRG_270t6t(cards);

			Define_DRG_323t(cards);

			Define_DRG_270t1(cards);

			Define_DRG_270t11(cards);

			Define_DRG_270t2(cards);

			Define_DRG_270t4(cards);

			Define_DRG_270t5(cards);

			Define_DRG_270t6(cards);

			Define_DRG_270t7(cards);

			Define_DRG_270t8(cards);

			Define_DRG_270t9(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_DRG_225(cards);

			Define_DRG_226(cards);

			Define_DRG_229(cards);

			Define_DRG_231(cards);

			Define_DRG_232(cards);

			Define_DRG_235(cards);

			Define_DRG_309(cards);

			Define_DRG_008(cards);

			Define_DRG_233(cards);

			Define_DRG_258(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_225t(cards);

			Define_DRG_258t(cards);

			Define_DRG_232t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_DRG_090(cards);

			Define_DRG_300(cards);

			Define_DRG_303(cards);

			Define_DRG_304(cards);

			Define_DRG_306(cards);

			Define_DRG_308(cards);

			Define_DRG_246(cards);

			Define_DRG_301(cards);

			Define_DRG_302(cards);

			Define_DRG_307(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_300e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_DRG_027(cards);

			Define_DRG_031(cards);

			Define_DRG_034(cards);

			Define_DRG_035(cards);

			Define_DRG_036(cards);

			Define_DRG_037(cards);

			Define_DRG_028(cards);

			Define_DRG_030(cards);

			Define_DRG_033(cards);

			Define_DRG_247(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_030e(cards);

			Define_DRG_074e(cards);

			Define_DRG_610e(cards);

			Define_DRG_035t(cards);

			Define_DRG_036t(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_DRG_096(cards);

			Define_DRG_211(cards);

			Define_DRG_216(cards);

			Define_DRG_218(cards);

			Define_DRG_223(cards);

			Define_DRG_224(cards);

			Define_DRG_215(cards);

			Define_DRG_217(cards);

			Define_DRG_219(cards);

			Define_DRG_248(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_068e(cards);

			Define_DRG_096e2(cards);

			Define_DRG_216e(cards);

			Define_DRG_217t(cards);

			Define_DRG_224t(cards);

			Define_DRG_224t2(cards);

			Define_DRG_238t14t3(cards);

			Define_DRG_620t4(cards);

			Define_DRG_620t5(cards);

			Define_DRG_620t6(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_DRG_201(cards);

			Define_DRG_202(cards);

			Define_DRG_203(cards);

			Define_DRG_207(cards);

			Define_DRG_208(cards);

			Define_DRG_209(cards);

			Define_DRG_204(cards);

			Define_DRG_205(cards);

			Define_DRG_206(cards);

			Define_DRG_250(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_202e(cards);

			Define_DRG_207t(cards);

			Define_DRG_209t(cards);

			Define_DRG_238t12t2(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_DRG_019(cards);

			Define_DRG_020(cards);

			Define_DRG_023(cards);

			Define_DRG_024(cards);

			Define_DRG_026(cards);

			Define_DRG_022(cards);

			Define_DRG_249(cards);

			Define_DRG_500(cards);

			Define_DRG_021(cards);

			Define_DRG_025(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_238t10e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_DRG_049(cards);

			Define_DRG_050(cards);

			Define_DRG_054(cards);

			Define_DRG_055(cards);

			Define_DRG_056(cards);

			Define_DRG_057(cards);

			Define_DRG_058(cards);

			Define_DRG_059(cards);

			Define_DRG_060(cards);

			Define_DRG_061(cards);

			Define_DRG_062(cards);

			Define_DRG_063(cards);

			Define_DRG_064(cards);

			Define_DRG_065(cards);

			Define_DRG_066(cards);

			Define_DRG_067(cards);

			Define_DRG_068(cards);

			Define_DRG_069(cards);

			Define_DRG_070(cards);

			Define_DRG_071(cards);

			Define_DRG_072(cards);

			Define_DRG_073(cards);

			Define_DRG_074(cards);

			Define_DRG_075(cards);

			Define_DRG_076(cards);

			Define_DRG_077(cards);

			Define_DRG_078(cards);

			Define_DRG_079(cards);

			Define_DRG_081(cards);

			Define_DRG_082(cards);

			Define_DRG_084(cards);

			Define_DRG_086(cards);

			Define_DRG_088(cards);

			Define_DRG_089(cards);

			Define_DRG_091(cards);

			Define_DRG_092(cards);

			Define_DRG_099(cards);

			Define_DRG_213(cards);

			Define_DRG_239(cards);

			Define_DRG_242(cards);

			Define_DRG_257(cards);

			Define_DRG_310(cards);

			Define_DRG_401(cards);

			Define_DRG_402(cards);

			Define_DRG_403(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_DRG_008e(cards);

			Define_DRG_049e(cards);

			Define_DRG_058e(cards);

			Define_DRG_059e(cards);

			Define_DRG_063e(cards);

			Define_DRG_084e(cards);

			Define_DRG_086e(cards);

			Define_DRG_088e(cards);

			Define_DRG_089e(cards);

			Define_DRG_096e(cards);

			Define_DRG_099t3e(cards);

			Define_DRG_215e(cards);

			Define_DRG_217e(cards);

			Define_DRG_225e(cards);

			Define_DRG_233e(cards);

			Define_DRG_235e(cards);

			Define_DRG_250e(cards);

			Define_DRG_257e3(cards);

			Define_DRG_308e(cards);

			Define_DRG_311e(cards);

			Define_DRG_319e4(cards);

			Define_DRG_401e(cards);

			Define_DRG_403e(cards);

			Define_DRG_650e(cards);

			Define_DRG_650e2(cards);

			Define_DRG_650e3(cards);

			Define_DRG_052(cards);

			Define_DRG_091t(cards);

			Define_DRG_099t2t(cards);

			Define_DRG_255t2(cards);

			Define_DRG_099t1(cards);

			Define_DRG_099t2(cards);

			Define_DRG_099t3(cards);

			Define_DRG_099t4(cards);

			Define_DRG_235d(cards);

			Define_DRG_401d(cards);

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
