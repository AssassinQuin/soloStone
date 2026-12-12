using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
	/// <summary>
	/// 在手里对一张牌做一个动作（熔锻）。写法同 TradeCardTask；动作有哪几种、花多少法力、做了什么都在 Actions/HandActionRules。
	/// 模拟器和重放按 PlayerTaskType.HAND_ACTION 认它。
	/// </summary>
	public sealed class HandActionTask : PlayerTask
	{
		private HandActionTask(Controller controller, IPlayable source)
		{
			PlayerTaskType = PlayerTaskType.HAND_ACTION;
			Game = controller.Game;
			Controller = controller;
			Source = source;
		}

		public static HandActionTask Any(Controller controller, IPlayable source) => new HandActionTask(controller, source);

		public static bool IsValid(Controller controller, IPlayable source) => controller != null && source != null
			&& controller.Game.State == State.RUNNING && controller.Game.Step == Step.MAIN_ACTION
			&& controller.Choice == null && controller.Game.CurrentPlayer == controller
			&& source.Game == controller.Game && source.Controller == controller && source.Zone == controller.HandZone
			&& controller.HandZone.Contains(source)
			&& HandActionRules.Cost(source) >= 0 && controller.RemainingMana >= HandActionRules.Cost(source);

		public override bool Process()
		{
			if (!IsValid(Controller, Source)) return false;
			int cost = HandActionRules.Cost(Source);
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.DECK_ACTION, Source.Id, "", 0, 0));
			int temporary = Math.Min(Controller.TemporaryMana, cost);
			Controller.TemporaryMana -= temporary;
			Controller.UsedMana += cost - temporary;
			Controller.TotalManaSpentThisGame += cost;
			Game.Facts.Paid(Controller, Source, cost, action: SabberStoneCore.Model.HistoryPaymentKind.Trade);
			HandActionRules.Perform(Controller, Source);
			// 和换牌、备战一样，做完结算一次。
			Game.DeathProcessingAndAuraUpdate();
			if (Game.History)
				Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
			return true;
		}

		public override string FullPrint() => $"HandActionTask => [{Controller.Name}] act on {Source}";
	}
}
