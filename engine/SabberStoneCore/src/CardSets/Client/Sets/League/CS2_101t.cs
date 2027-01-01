// 死亡骑士多卡聚合文件（拆单卡走 LegacyConvert --rename-single 批次）；[LeagueCard] 反射自动注册。
﻿using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class MiningCasualties
    {

        // CS2_101t：白银之手新兵，白板（定义来自自带文件）。
        [LeagueCard("CS2_101t", 1652, UsesLegacy = true)]
        internal static void ConfigureRecruit(Card card) => card.Implemented = true;
    }
}

namespace SabberStoneCore.CardSets.Standard
{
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
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Zones;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using static SabberStoneCore.Enchants.Enchants;
	using SabberStoneCore.src.Loader;
	using System.Collections;
	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class CoreCardsGen
	{
		private static void Define_CS2_101t(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [CS2_101t] Silver Hand Recruit (*) - COST:1 [ATK:1/HP:1]
			// - Set: core, Rarity: free
			// --------------------------------------------------------
			cards.Add("CS2_101t", new CardDef());
		}
	}
}
