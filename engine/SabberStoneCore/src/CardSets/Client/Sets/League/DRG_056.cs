using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 空降歹徒（DRG_056）：「在你使用一张海盗牌后，从你的手牌中召唤本随从。」
    /// 上游自带的脚本是空的 TODO；这是自带卡牌文件里的卡，没有校正版，登记后全套对局（不只联赛）
    /// 都有了行为。手里挂着（HAND 激活），我方打出海盗牌（随从、法术都算）之后把自己召唤下场
    /// （SummonStackTask 从手里召唤，场上满了就作罢）。打出它自己时它已经离开手牌、触发电撤掉了，
    /// 不会再触发一次。
    /// </summary>
    internal static class ParachuteBrigand
    {
        internal const int DbfId = 55401;

        [LeagueCard("DRG_056", 55401, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = ComplexTask.Create(new IncludeTask(EntityType.SOURCE), new SummonStackTask(true)) } };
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
		private static void Define_DRG_056(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_056] Parachute Brigand - COST:2 [ATK:2/HP:2]
			// - Race: pirate, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: [x]After you play a Pirate,
			//       summon this minion
			//       from your hand.
			// --------------------------------------------------------
			cards.Add("DRG_056", new CardDef(new Power
			{
				// TODO [DRG_056] Parachute Brigand && Test: Parachute Brigand_DRG_056
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
