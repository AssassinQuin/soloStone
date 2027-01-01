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

#if NOSPAN
using SabberStoneCore.Model.Zones;
#else
using System;
#endif
using System.Linq;
using System.Collections.Generic;
using System.Xml.Linq;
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
	public partial class TrollCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_TRL_065(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_TRL_065h(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_TRL_223(cards);

			Define_TRL_232(cards);

			Define_TRL_240(cards);

			Define_TRL_241(cards);

			Define_TRL_341(cards);

			Define_TRL_343(cards);

			Define_TRL_243(cards);

			Define_TRL_244(cards);

			Define_TRL_254(cards);

			Define_TRL_255(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_254ae(cards);

			Define_TRL_255e(cards);

			Define_TRL_232t(cards);

			Define_TRL_254t(cards);

			Define_TRL_341t(cards);

			Define_TRL_343at1(cards);

			Define_TRL_343at2(cards);

			Define_TRL_343bt1(cards);

			Define_TRL_343bt2(cards);

			Define_TRL_343ct1(cards);

			Define_TRL_343ct2(cards);

			Define_TRL_343dt1(cards);

			Define_TRL_343dt2(cards);

			Define_TRL_343et1(cards);

			Define_TRL_254a(cards);

			Define_TRL_254b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_TRL_348(cards);

			Define_TRL_349(cards);

			Define_TRL_900(cards);

			Define_TRL_901(cards);

			Define_TRL_119(cards);

			Define_TRL_339(cards);

			Define_TRL_347(cards);

			Define_TRL_566(cards);
			Define_TRL_111(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_347t(cards);

			Define_TRL_348t(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_TRL_311(cards);

			Define_TRL_315(cards);

			Define_TRL_316(cards);

			Define_TRL_318(cards);

			Define_TRL_319(cards);

			Define_TRL_390(cards);

			Define_TRL_310(cards);

			Define_TRL_313(cards);

			Define_TRL_317(cards);

			Define_TRL_400(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_310e(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_TRL_300(cards);

			Define_TRL_306(cards);

			Define_TRL_308(cards);

			Define_TRL_309(cards);

			Define_TRL_545(cards);

			Define_TRL_302(cards);

			Define_TRL_305(cards);

			Define_TRL_307(cards);

			Define_TRL_304(cards);

			Define_TRL_543(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_302e(cards);

			Define_TRL_309t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_TRL_131(cards);

			Define_TRL_259(cards);

			Define_TRL_260(cards);

			Define_TRL_408(cards);

			Define_TRL_501(cards);

			Define_TRL_502(cards);

			Define_TRL_097(cards);

			Define_TRL_128(cards);

			Define_TRL_258(cards);

			Define_TRL_500(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_500e(cards);

			Define_TRL_502e(cards);

			Define_TRL_131t(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_TRL_071(cards);

			Define_TRL_077(cards);

			Define_TRL_092(cards);

			Define_TRL_126(cards);

			Define_TRL_409(cards);

			Define_TRL_124(cards);

			Define_TRL_127(cards);

			Define_TRL_156(cards);

			Define_TRL_157(cards);

			Define_TRL_074(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_409e(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_TRL_059(cards);

			Define_TRL_060(cards);

			Define_TRL_085(cards);

			Define_TRL_345(cards);

			Define_TRL_522(cards);

			Define_TRL_012(cards);

			Define_TRL_058(cards);

			Define_TRL_082(cards);

			Define_TRL_351(cards);

			Define_TRL_352(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_059e(cards);

			Define_TRL_082e(cards);

			Define_TRL_351t(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_TRL_247(cards);

			Define_TRL_251(cards);

			Define_TRL_252(cards);

			Define_TRL_253(cards);

			Define_TRL_257(cards);

			Define_TRL_551(cards);

			Define_TRL_245(cards);

			Define_TRL_246(cards);

			Define_TRL_249(cards);

			Define_TRL_555(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_TRL_323(cards);

			Define_TRL_326(cards);

			Define_TRL_327(cards);

			Define_TRL_328(cards);

			Define_TRL_329(cards);

			Define_TRL_321(cards);

			Define_TRL_324(cards);

			Define_TRL_362(cards);

			Define_TRL_325(cards);

			Define_TRL_360(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_329e(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_TRL_010(cards);

			Define_TRL_015(cards);

			Define_TRL_020(cards);

			Define_TRL_057(cards);

			Define_TRL_096(cards);

			Define_TRL_151(cards);

			Define_TRL_312(cards);

			Define_TRL_363(cards);

			Define_TRL_405(cards);

			Define_TRL_406(cards);

			Define_TRL_407(cards);

			Define_TRL_503(cards);

			Define_TRL_504(cards);

			Define_TRL_505(cards);

			Define_TRL_506(cards);

			Define_TRL_507(cards);

			Define_TRL_508(cards);

			Define_TRL_509(cards);

			Define_TRL_512(cards);

			Define_TRL_513(cards);

			Define_TRL_514(cards);

			Define_TRL_515(cards);

			Define_TRL_516(cards);

			Define_TRL_517(cards);

			Define_TRL_520(cards);

			Define_TRL_521(cards);

			Define_TRL_523(cards);

			Define_TRL_524(cards);

			Define_TRL_525(cards);

			Define_TRL_526(cards);

			Define_TRL_527(cards);

			Define_TRL_528(cards);

			Define_TRL_530(cards);

			Define_TRL_531(cards);

			Define_TRL_532(cards);

			Define_TRL_533(cards);

			Define_TRL_535(cards);

			Define_TRL_537(cards);

			Define_TRL_541(cards);

			Define_TRL_542(cards);

			Define_TRL_546(cards);

			Define_TRL_550(cards);

			Define_TRL_564(cards);

			Define_TRL_569(cards);

			Define_TRL_570(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_TRL_058e(cards);

			Define_TRL_071e(cards);

			Define_TRL_074e(cards);

			Define_TRL_077e(cards);

			Define_TRL_092e(cards);

			Define_TRL_096e(cards);

			Define_TRL_111e1(cards);

			Define_TRL_119e(cards);

			Define_TRL_243e(cards);

			Define_TRL_244e(cards);

			Define_TRL_249e(cards);

			Define_TRL_251e(cards);

			Define_TRL_304e(cards);

			Define_TRL_312e(cards);

			Define_TRL_319e(cards);

			Define_TRL_327e(cards);

			Define_TRL_390e2(cards);

			Define_TRL_405e(cards);

			Define_TRL_406e(cards);

			Define_TRL_407e(cards);

			Define_TRL_501e(cards);

			Define_TRL_505e(cards);

			Define_TRL_506e(cards);

			Define_TRL_509te(cards);

			Define_TRL_514e(cards);

			Define_TRL_517e2(cards);

			Define_TRL_528e(cards);

			Define_TRL_537e(cards);

			Define_TRL_545e(cards);

			Define_TRL_901e(cards);

			Define_TRL_020t(cards);

			Define_TRL_151t(cards);

			Define_TRL_316t(cards);

			Define_TRL_363t(cards);

			Define_TRL_503t(cards);

			Define_TRL_507t(cards);

			Define_TRL_531t(cards);

			Define_TRL_509t(cards);

			Define_TRL_541t(cards);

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
			Warrior(cards);
			WarriorNonCollect(cards);
			Neutral(cards);
			NeutralNonCollect(cards);
		}
	}
}
