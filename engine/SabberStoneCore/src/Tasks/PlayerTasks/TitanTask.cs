using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
	/// <summary>
	/// 用泰坦的一个技能（代替攻击）。写法同 ActivateOldGodTask：一个任务一个技能，列在 Controller.Options 里，
	/// 挂着 Game.OptionsDecisionId 防止过期的选项被接受。技能是什么、怎么结算是 Actions/TitanRules 的事。
	/// 模拟器和重放按 PlayerTaskType.TITAN 认它，记录里 pick 写的是技能牌的卡牌 ID。
	/// </summary>
	public sealed class TitanTask : PlayerTask
	{
		internal long DecisionId { get; }

		/// <summary>要用的技能牌（卡表里 0 费的法术衍生物）；target 是它要的目标，没有就是 null。</summary>
		public Card Ability { get; }

		/// <summary>技能在 Card.TitanAbilities 里的下标。</summary>
		public int Index { get; }

		internal TitanTask(Controller owner, Minion source, Card ability, int index, ICharacter target = null)
		{
			PlayerTaskType = PlayerTaskType.TITAN;
			Game = owner.Game;
			Controller = owner;
			Source = source;
			Ability = ability;
			Index = index;
			Target = target;
			DecisionId = Game.OptionsDecisionId;
		}

		public static bool IsValid(Controller controller, Minion source, Card ability, int index, ICharacter target = null) =>
			controller != null && source != null && ability != null
			&& TitanRules.CanUse(controller, source, index)
			&& (!ability.MustHaveTargetToPlay || target != null);

		public override bool Process() => Source is Minion body && TitanRules.Use(Controller, body, Index, Target);

		public override string FullPrint() =>
			$"TitanTask => [{Controller.Name}] {Source} uses {Ability.Id}" + (Target != null ? $" on {Target}" : "");
	}
}
