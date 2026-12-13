using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
	/// <summary>
	/// 发射星舰（Actions/StarshipRules）。写法同 TitanTask：挂在 Game.OptionsDecisionId 上防止过期的选项被接受，
	/// 列在 Controller.Options 里。船是什么、怎么结算是 StarshipRules 的事；模拟器和重放按
	/// PlayerTaskType.LAUNCH_STARSHIP 认它，记录里 pick 写的是船的卡牌 ID。
	/// </summary>
	public sealed class LaunchStarshipTask : PlayerTask
	{
		internal long DecisionId { get; }

		/// <summary>要发射的船（卡表里 0/0 的衍生物；圣骑士、萨满、战士是 SC_999t，其余 GDB_100t2）。</summary>
		public Card Ship { get; }

		internal LaunchStarshipTask(Controller owner, Card ship)
		{
			PlayerTaskType = PlayerTaskType.LAUNCH_STARSHIP;
			Game = owner.Game;
			Controller = owner;
			Ship = ship;
			DecisionId = Game.OptionsDecisionId;
		}

		public static bool IsValid(Controller controller, Card ship) =>
			controller != null && ship != null && StarshipRules.CanLaunch(controller);

		public override bool Process() => StarshipRules.Launch(Controller);

		public override string FullPrint() => $"LaunchStarshipTask => [{Controller.Name}] launches {Ship.Id}";
	}
}
