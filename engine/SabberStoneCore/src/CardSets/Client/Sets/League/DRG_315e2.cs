// DRG_315 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class Embiggen
    {

        // Costly Embiggening（DRG_315e2，dbf 55044）：「Costs (1) more.」费用附魔。费用要用 typed 效果（Cost.Effect），
        // 裸 Effect(GameTag.COST) 在永久附魔里只写 tag、费用读不到（Attack_N 同一条坑）。≥10 费的牌不挂（森然巨化自己判，见 Configure）。
        [LeagueCard("DRG_315e2", 55044, UsesLegacy = true)]
        internal static void ConfigureCostEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Cost.Effect(EffectOperator.ADD, 1)) };
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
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

	public partial class DragonsCardsGen
	{
		private static void Define_DRG_315e2(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------ ENCHANTMENT - DRUID
			// [DRG_315e2] Costly Embiggening (*) - COST:0
			// - Set: dragons,
			// --------------------------------------------------------
			// Text: Costs (1) more.
			// --------------------------------------------------------
			cards.Add("DRG_315e2", new CardDef(new Power
			{
				// TODO [DRG_315e2] Costly Embiggening && Test: Costly Embiggening_DRG_315e2
				Enchant = new Enchant(Effects.AddCost(1))
			}));
		}
	}
}
