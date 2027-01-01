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
	public partial class UldumCardsGen
	{
		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_ULD_131p(cards);

			Define_ULD_140p(cards);

			Define_ULD_155p(cards);

			Define_ULD_291p(cards);

			Define_ULD_326p(cards);

			Define_ULD_431p(cards);

			Define_ULD_433p(cards);

			Define_ULD_711p3(cards);

			Define_ULD_724p(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_ULD_133(cards);

			Define_ULD_137(cards);

			Define_ULD_138(cards);

			Define_ULD_139(cards);

			Define_ULD_292(cards);

			Define_ULD_131(cards);

			Define_ULD_134(cards);

			Define_ULD_135(cards);

			Define_ULD_136(cards);

			Define_ULD_273(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_288e(cards);

			Define_ULD_292ae(cards);

			Define_ULD_134t(cards);

			Define_ULD_135at(cards);

			Define_ULD_137t(cards);

			Define_ULD_135a(cards);

			Define_ULD_135b(cards);

			Define_ULD_292a(cards);

			Define_ULD_292b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_ULD_151(cards);

			Define_ULD_154(cards);

			Define_ULD_156(cards);

			Define_ULD_212(cards);

			Define_ULD_410(cards);

			Define_ULD_152(cards);

			Define_ULD_155(cards);

			Define_ULD_429(cards);

			Define_ULD_713(cards);

			Define_ULD_430(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_155e(cards);

			Define_ULD_410e(cards);

			Define_ULD_154t(cards);

			Define_ULD_156t(cards);

			Define_ULD_156t2(cards);

			Define_ULD_156t3(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_ULD_236(cards);

			Define_ULD_238(cards);

			Define_ULD_240(cards);

			Define_ULD_293(cards);

			Define_ULD_329(cards);

			Define_ULD_435(cards);

			Define_ULD_216(cards);

			Define_ULD_239(cards);

			Define_ULD_433(cards);

			Define_ULD_726(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_435e(cards);

			Define_ULD_726e(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_ULD_145(cards);

			Define_ULD_207(cards);

			Define_ULD_217(cards);

			Define_ULD_438(cards);

			Define_ULD_439(cards);

			Define_ULD_500(cards);

			Define_ULD_143(cards);

			Define_ULD_431(cards);

			Define_ULD_716(cards);

			Define_ULD_728(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_143e(cards);

			Define_ULD_145e(cards);

			Define_ULD_431e(cards);

			Define_ULD_716e2(cards);

			Define_ULD_439t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_ULD_262(cards);

			Define_ULD_266(cards);

			Define_ULD_268(cards);

			Define_ULD_269(cards);

			Define_ULD_270(cards);

			Define_ULD_265(cards);

			Define_ULD_272(cards);

			Define_ULD_714(cards);

			Define_ULD_718(cards);

			Define_ULD_724(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_262e(cards);

			Define_ULD_266e(cards);

			Define_ULD_724e(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_ULD_186(cards);

			Define_ULD_231(cards);

			Define_ULD_280(cards);

			Define_ULD_288(cards);

			Define_ULD_327(cards);

			Define_ULD_286(cards);

			Define_ULD_326(cards);

			Define_ULD_328(cards);

			Define_ULD_715(cards);

			Define_ULD_285(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_285e(cards);

			Define_ULD_286t(cards);

			Define_ULD_326t(cards);

			Define_ULD_715t(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_ULD_158(cards);

			Define_ULD_169(cards);

			Define_ULD_170(cards);

			Define_ULD_173(cards);

			Define_ULD_276(cards);

			Define_ULD_171(cards);

			Define_ULD_172(cards);

			Define_ULD_181(cards);

			Define_ULD_291(cards);

			Define_ULD_413(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_171e(cards);

			Define_ULD_173e(cards);

			Define_ULD_433e(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_ULD_161(cards);

			Define_ULD_162(cards);

			Define_ULD_163(cards);

			Define_ULD_165(cards);

			Define_ULD_167(cards);

			Define_ULD_168(cards);

			Define_ULD_140(cards);

			Define_ULD_160(cards);

			Define_ULD_324(cards);

			Define_ULD_717(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_140e(cards);

			Define_ULD_163e(cards);

			Define_ULD_168e(cards);

			Define_ULD_168e2(cards);

			Define_ULD_168e3(cards);

			Define_ULD_162t(cards);

			Define_ULD_324t(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_ULD_195(cards);

			Define_ULD_206(cards);

			Define_ULD_253(cards);

			Define_ULD_258(cards);

			Define_ULD_709(cards);

			Define_ULD_720(cards);

			Define_ULD_256(cards);

			Define_ULD_707(cards);

			Define_ULD_711(cards);

			Define_ULD_708(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_711t(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_ULD_003(cards);

			Define_ULD_157(cards);

			Define_ULD_174(cards);

			Define_ULD_177(cards);

			Define_ULD_178(cards);

			Define_ULD_179(cards);

			Define_ULD_180(cards);

			Define_ULD_182(cards);

			Define_ULD_183(cards);

			Define_ULD_184(cards);

			Define_ULD_185(cards);

			Define_ULD_188(cards);

			Define_ULD_189(cards);

			Define_ULD_190(cards);

			Define_ULD_191(cards);

			Define_ULD_193(cards);

			Define_ULD_194(cards);

			Define_ULD_196(cards);

			Define_ULD_197(cards);

			Define_ULD_198(cards);

			Define_ULD_205(cards);

			Define_ULD_208(cards);

			Define_ULD_209(cards);

			Define_ULD_214(cards);

			Define_ULD_215(cards);

			Define_ULD_229(cards);

			Define_ULD_250(cards);

			Define_ULD_271(cards);

			Define_ULD_274(cards);

			Define_ULD_275(cards);

			Define_ULD_282(cards);

			Define_ULD_289(cards);

			Define_ULD_290(cards);

			Define_ULD_304(cards);

			Define_ULD_309(cards);

			Define_ULD_450(cards);

			Define_ULD_702(cards);

			Define_ULD_703(cards);

			Define_ULD_705(cards);

			Define_ULD_706(cards);

			Define_ULD_712(cards);

			Define_ULD_719(cards);

			Define_ULD_721(cards);

			Define_ULD_723(cards);

			Define_ULD_727(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_ULD_179e(cards);

			Define_ULD_183e(cards);

			Define_ULD_185e(cards);

			Define_ULD_189e(cards);

			Define_ULD_191e(cards);

			Define_ULD_197e(cards);

			Define_ULD_214e(cards);

			Define_ULD_217e(cards);

			Define_ULD_256e(cards);

			Define_ULD_258e(cards);

			Define_ULD_290e(cards);

			Define_ULD_291pe(cards);

			Define_ULD_309e(cards);

			Define_ULD_616e(cards);

			Define_ULD_728e(cards);

			Define_ULD_174t(cards);

			Define_ULD_215t(cards);

			Define_ULD_430t(cards);

			Define_ULD_616(cards);

			Define_ULD_705t(cards);

			Define_ULD_178a(cards);

			Define_ULD_178a2(cards);

			Define_ULD_178a3(cards);

			Define_ULD_178a4(cards);

			Define_ULD_209t(cards);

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
