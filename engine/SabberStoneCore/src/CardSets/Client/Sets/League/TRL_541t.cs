// 哈卡的鲜血（TRL_541t，dbf 50455）：哈卡亡语洗进双方牌库的「抽到即施放」法术，卡文两句「造成 3 点伤害，
// 之后将两张该牌的复制洗入你的牌库」。基线文件的定义多出一句卡文外的 DrawTask（抽到即施放本身已另抽一张，
// 这一句让每次抽到即施放多抽一张、连成抽血级联）；本文件整体替换成卡文的两句（proof：tests/league/Cards/TRL_541t.cs）。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class HakkarsBlood
    {
        internal const int DbfId = 50455;

        [LeagueCard("TRL_541t", DbfId, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                TopdeckTask = ComplexTask.Create(
                    new DamageTask(3, EntityType.HERO),
                    new CopyTask(EntityType.SOURCE, Zone.DECK, 2))
            };
        }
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

	public partial class TrollCardsGen
	{
		private static void Define_TRL_541t(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- SPELL - NEUTRAL
			// [TRL_541t] Corrupted Blood (*) - COST:1
			// - Set: troll,
			// --------------------------------------------------------
			// Text: <b>Casts When Drawn</b>
			//       Take 3 damage. After you draw, shuffle two copies of this into your deck.
			// --------------------------------------------------------
			// GameTag:
			// - ImmuneToSpellpower = 1
			// - TOPDECK = 1
			// --------------------------------------------------------
			// RefTag:
			// - CASTSWHENDRAWN = 1
			// --------------------------------------------------------
			cards.Add("TRL_541t", new CardDef(new Power
			{
				TopdeckTask = ComplexTask.Create(
					new DamageTask(3, EntityType.HERO),
					new CopyTask(EntityType.SOURCE, Zone.DECK, 2))
			}));
		}
	}
}
