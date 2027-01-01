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
using System.Collections.Generic;
using System.Linq;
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
	public partial class BoomsdayCardsGen
	{
		private static void Heroes(IDictionary<string, CardDef> cards)
		{
			Define_BOT_238(cards);

			Define_BOT_914h(cards);

		}

		private static void HeroPowers(IDictionary<string, CardDef> cards)
		{
			Define_BOT_238p(cards);

			Define_BOT_238p1(cards);

			Define_BOT_238p2(cards);

			Define_BOT_238p3(cards);

			Define_BOT_238p4(cards);

			Define_BOT_238p6(cards);

		}

		private static void Druid(IDictionary<string, CardDef> cards)
		{
			Define_BOT_419(cards);

			Define_BOT_422(cards);

			Define_BOT_423(cards);

			Define_BOT_434(cards);

			Define_BOT_507(cards);

			Define_BOT_523(cards);

			Define_BOT_054(cards);

			Define_BOT_404(cards);

			Define_BOT_420(cards);

			Define_BOT_444(cards);

		}

		private static void DruidNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_423e(cards);

			Define_BOT_434e(cards);

			Define_BOT_434e2(cards);

			Define_BOT_444e(cards);

			Define_BOT_422a(cards);

			Define_BOT_422b(cards);

		}

		private static void Hunter(IDictionary<string, CardDef> cards)
		{
			Define_BOT_034(cards);

			Define_BOT_035(cards);

			Define_BOT_038(cards);

			Define_BOT_039(cards);

			Define_BOT_251(cards);

			Define_BOT_033(cards);

			Define_BOT_402(cards);

			Define_BOT_429(cards);

			Define_BOT_437(cards);

			Define_BOT_438(cards);

		}

		private static void HunterNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_038e(cards);

			Define_BOT_251e(cards);

			Define_BOT_438e(cards);

		}

		private static void Mage(IDictionary<string, CardDef> cards)
		{
			Define_BOT_103(cards);

			Define_BOT_256(cards);

			Define_BOT_531(cards);

			Define_BOT_601(cards);

			Define_BOT_604(cards);

			Define_BOT_101(cards);

			Define_BOT_254(cards);

			Define_BOT_257(cards);

			Define_BOT_453(cards);

			Define_BOT_600(cards);

		}

		private static void MageNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_257e(cards);

			Define_BOT_531e(cards);

			Define_BOT_531e2(cards);

		}

		private static void Paladin(IDictionary<string, CardDef> cards)
		{
			Define_BOT_236(cards);

			Define_BOT_537(cards);

			Define_BOT_906(cards);

			Define_BOT_910(cards);

			Define_BOT_911(cards);

			Define_BOT_234(cards);

			Define_BOT_436(cards);

			Define_BOT_908(cards);

			Define_BOT_909(cards);

			Define_BOT_912(cards);

		}

		private static void PaladinNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_436e(cards);

			Define_BOT_910e(cards);

			Define_BOT_911e(cards);

			Define_BOT_537t(cards);

		}

		private static void Priest(IDictionary<string, CardDef> cards)
		{
			Define_BOT_216(cards);

			Define_BOT_258(cards);

			Define_BOT_509(cards);

			Define_BOT_558(cards);

			Define_BOT_566(cards);

			Define_BOT_219(cards);

			Define_BOT_435(cards);

			Define_BOT_517(cards);

			Define_BOT_529(cards);

			Define_BOT_567(cards);

		}

		private static void PriestNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_219e(cards);

			Define_BOT_219te(cards);

			Define_BOT_258e(cards);

			Define_BOT_529e(cards);

			Define_BOT_558e(cards);

			Define_BOT_566e(cards);

			Define_BOT_566e2(cards);

			Define_BOT_567e(cards);

			Define_BOT_219t(cards);

		}

		private static void Rogue(IDictionary<string, CardDef> cards)
		{
			Define_BOT_243(cards);

			Define_BOT_283(cards);

			Define_BOT_288(cards);

			Define_BOT_565(cards);

			Define_BOT_576(cards);

			Define_BOT_084(cards);

			Define_BOT_087(cards);

			Define_BOT_242(cards);

			Define_BOT_508(cards);

			Define_BOT_286(cards);

		}

		private static void RogueNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_087e(cards);

			Define_BOT_243e(cards);

			Define_BOT_283e(cards);

			Define_BOT_576e(cards);

			Define_BOT_565t(cards);

		}

		private static void Shaman(IDictionary<string, CardDef> cards)
		{
			Define_BOT_291(cards);

			Define_BOT_407(cards);

			Define_BOT_411(cards);

			Define_BOT_533(cards);

			Define_BOT_543(cards);

			Define_BOT_093(cards);

			Define_BOT_099(cards);

			Define_BOT_245(cards);

			Define_BOT_246(cards);

			Define_BOT_451(cards);

		}

		private static void ShamanNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_411e(cards);

			Define_BOT_411e2(cards);

		}

		private static void Warlock(IDictionary<string, CardDef> cards)
		{
			Define_BOT_224(cards);

			Define_BOT_226(cards);

			Define_BOT_433(cards);

			Define_BOT_443(cards);

			Define_BOT_536(cards);

			Define_BOT_222(cards);

			Define_BOT_263(cards);

			Define_BOT_521(cards);

			Define_BOT_568(cards);

			Define_BOT_913(cards);

		}

		private static void WarlockNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_226e(cards);

			Define_BOT_263e(cards);

			Define_BOT_443e(cards);

			Define_BOT_568e(cards);

		}

		private static void Warrior(IDictionary<string, CardDef> cards)
		{
			Define_BOT_059(cards);

			Define_BOT_104(cards);

			Define_BOT_218(cards);

			Define_BOT_237(cards);

			Define_BOT_042(cards);

			Define_BOT_067(cards);

			Define_BOT_069(cards);

			Define_BOT_299(cards);

			Define_BOT_406(cards);

		}

		private static void WarriorNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_067e(cards);

			Define_BOT_069e(cards);

			Define_BOT_218t(cards);

			Define_BOT_042t(cards);

		}

		private static void Neutral(IDictionary<string, CardDef> cards)
		{
			Define_BOT_020(cards);

			Define_BOT_021(cards);

			Define_BOT_031(cards);

			Define_BOT_050(cards);

			Define_BOT_066(cards);

			Define_BOT_079(cards);

			Define_BOT_083(cards);

			Define_BOT_098(cards);

			Define_BOT_102(cards);

			Define_BOT_107(cards);

			Define_BOT_267(cards);

			Define_BOT_270(cards);

			Define_BOT_280(cards);

			Define_BOT_296(cards);

			Define_BOT_308(cards);

			Define_BOT_309(cards);

			Define_BOT_312(cards);

			Define_BOT_401(cards);

			Define_BOT_413(cards);

			Define_BOT_414(cards);

			Define_BOT_424(cards);

			Define_BOT_431(cards);

			Define_BOT_445(cards);

			Define_BOT_447(cards);

			Define_BOT_448(cards);

			Define_BOT_511(cards);

			Define_BOT_532(cards);

			Define_BOT_534(cards);

			Define_BOT_535(cards);

			Define_BOT_538(cards);

			Define_BOT_539(cards);

			Define_BOT_540(cards);

			Define_BOT_544(cards);

			Define_BOT_548(cards);

			Define_BOT_550(cards);

			Define_BOT_552(cards);

			Define_BOT_555(cards);

			Define_BOT_559(cards);

			Define_BOT_562(cards);

			Define_BOT_563(cards);

			Define_BOT_573(cards);

			Define_BOT_603(cards);

			Define_BOT_606(cards);

			Define_BOT_700(cards);

			Define_BOT_907(cards);

			Define_BOT_914(cards);

		}

		private static void NeutralNonCollect(IDictionary<string, CardDef> cards)
		{
			Define_BOT_020e(cards);

			Define_BOT_021e(cards);

			Define_BOT_035e(cards);

			Define_BOT_039e(cards);

			Define_BOT_079e(cards);

			Define_BOT_083e(cards);

			Define_BOT_107e(cards);

			Define_BOT_234e(cards);

			Define_BOT_237e(cards);

			Define_BOT_238e(cards);

			Define_BOT_238e2(cards);

			Define_BOT_280e(cards);

			Define_BOT_296e(cards);

			Define_BOT_312e(cards);

			Define_BOT_413e(cards);

			Define_BOT_422ae(cards);

			Define_BOT_437e(cards);

			Define_BOT_517e(cards);

			Define_BOT_543e(cards);

			Define_BOT_548e(cards);

			Define_BOT_550e(cards);

			Define_BOT_559e(cards);

			Define_BOT_562e(cards);

			Define_BOT_563e(cards);

			Define_BOT_700e(cards);

			Define_BOT_906e(cards);

			Define_BOT_907e(cards);

			Define_BOT_066t(cards);

			Define_BOT_102t(cards);

			Define_BOT_270t(cards);

			Define_BOT_312t(cards);

			Define_BOT_445t(cards);

			Define_BOT_511t(cards);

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
