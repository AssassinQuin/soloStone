using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 「本回合作答过的、由场上实体引出的选择」的计数，每位玩家一个（路线 A 0.2(a)；价值网络 V2 修订把它编成单独一行，
    /// 任何「激活场上牌」的卡受益，不点名某张卡）。
    /// <para>
    /// 作答的两条路都记一笔：任务路在 <c>Game.Process</c>（ChooseTask 的换牌除外——它读作答那一刻还开着的
    /// <c>choice.SourceId</c>；ActivateOldGodTask、ActivateLocationTask、TitanTask 读任务的 Source），
    /// 挂起效果（新式决定）在 <c>Game.TryAnswerCore</c> 的提交点（同一个 SourceId）。
    /// 「由场上实体引出」读来源实体在作答那一刻的区：PLAY 上的随从或地标才算——手牌法术引出的发现和目标
    /// （来源是手牌/墓地里的那张法术）、攻击、打出手牌、英雄技能都不算。引擎自主的作答（AnswerAutonomous）也是作答，照记。
    /// </para>
    /// <para>
    /// 回合计数：回合结束两边一起清零（<c>Model/Game.cs</c> 的回合结束，和英雄的「本回合受到的伤害」同一处），
    /// 每个回合从零开始。Rewind 的快照重放路（<c>Process</c> 里 ProcessCore 之前就返回的那条）不是作答，不计。
    /// </para>
    /// </summary>
    public static class AnsweredChoicesRules
    {
        /// <summary>玩家身上的内部标签（≥ 32700 的引擎内部段）：本回合作答过的、由场上实体引出的选择数。</summary>
        public const GameTag AnsweredBoardChoices = (GameTag)32700;

        /// <summary>
        /// 引出一次作答的来源是不是「场上实体」：PLAY 上的随从或地标。英雄、英雄技能、手牌和墓地里的牌都不算。
        /// 判定用调用那一刻的区——两条作答路都要在作答被接受前（作答会关掉选择、执行任务）问。
        /// </summary>
        public static bool RaisedByBoardEntity(IPlayable source) =>
            source != null && (source is Minion || source is BoardObject) && source.Zone?.Type == Zone.PLAY;

        /// <summary>一次作答被接受，记一笔。</summary>
        public static void Answered(Controller player) => player[AnsweredBoardChoices]++;

        public static bool IsInternalTag(GameTag tag) => tag == AnsweredBoardChoices;
    }
}
