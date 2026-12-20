using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 多米诺效应（MIS_027，dbf 104853）：联赛新卡，3 费法术。
    /// 「对一个随从造成 $2 点伤害。向左或向右重复，每次多 1 点伤害。」目标先吃 2 点（吃法强）；
    /// 然后看目标在结算时战场上的左右邻居（BoardZone.Interactable 的相邻位，不含休眠/不可互动）：
    /// 两侧都有可选的邻居时，经挂起选择（SelectEntityThenContinueTask，对局外面用
    /// Game.GetPendingDecisions / Game.TryAnswer 回答）让施法者选左邻或右邻，从选中那张沿该方向
    /// 3、4、5……直到场边；只有一侧可选（包括另一侧被隐身/免疫这类指定资格挡掉）时不弹选择，
    /// 直接沿那一侧连；目标孤零零在场时只吃 2 点。链上的伤害不逐个结算死亡：死亡统一等到
    /// 整条链结束（挂起效果收尾里的 DeathProcessingAndAuraUpdate）。间接施放（不能问玩家时）
    /// 走引擎的自动路径：候选里第一个（左邻）。
    /// </summary>
    internal static class DominoEffect
    {
        internal const int DbfId = 104853;

        /// <summary>方向选择的挂起配方键，模块名带版本。</summary>
        private const string RecipeKey = "league/mis-027-domino/v1";

        /// <summary>方向选择器：只在第 2 步捕捉到的目标两邻里选，两边都放行。</summary>
        private static readonly SelectorSpec Direction = new SelectorSpec(
            SelectorSource.CapturedBoard, SelectorSide.Both, cardType: CardType.MINION);

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 764e9c2f8ad4）。
        [LeagueCard("MIS_027", 104853, Version = "764e9c2f8ad4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 需要一个随从目标才打得出去。
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            // 手里打出时挂起等玩家选方向；被别的效果间接施放时 DecisionSpellTask 自动收尾。
            card.Power = new Power {
                PowerTask = new DecisionSpellTask(RecipeKey,
                    new CustomTask(DealAndCapture),
                    new SelectEntityThenContinueTask(Direction),
                    new CustomTask(ChainFromChoice))
            };
        }

        // 第 1 步：给目标 2 点（吃法强），捕捉两邻；只剩一个可选方向时当场连完，不给选择器留候选。
        private static void DealAndCapture(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            if (!(target is Minion origin) || origin.Zone != origin.Controller.BoardZone) return;
            new EffectContext(game, controller.Id, source.Id, origin.Id, stack)
                .Damage(origin.Id, 2, spellDamage: true);

            Minion[] board = origin.Controller.BoardZone.Interactable;
            int position = Array.IndexOf(board, origin);
            if (position < 0) return;
            Minion left = position > 0 ? board[position - 1] : null;
            Minion right = position < board.Length - 1 ? board[position + 1] : null;
            if (left == null && right == null) return;

            EffectFrame frame = game.Resolution.CurrentEffect;
            var candidates = new List<int>(2);
            if (left != null) candidates.Add(left.Id);
            if (right != null) candidates.Add(right.Id);
            frame.CapturedCandidateIds = candidates.ToArray();

            // 和选择器同一套资格（隐身/免疫/不可被法术指定）：少一侧就当作只有一侧，直接连。
            var eligible = candidates.Where(id => SelectorSpec.Matches(game, controller, frame, Direction, id))
                .ToArray();
            if (eligible.Length == 2) return;                    // 两侧都可选：挂起，交给玩家
            frame.CapturedCandidateIds = Array.Empty<int>();     // 选择器看到空候选就静默收尾
            foreach (int id in eligible) ChainFrom(game, controller, source, stack, origin, id);
        }

        // 第 3 步：挂起选择回来后，从选中的邻居沿同一方向 3、4、5……连到场边。
        private static void ChainFromChoice(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            int chosen = game.Resolution.CurrentEffect?.LastSelectionEntityId ?? 0;
            if (chosen == 0 || !(target is Minion origin)) return;
            ChainFrom(game, controller, source, stack, origin, chosen);
        }

        // 从 startId（目标的相邻随从）沿它相对目标的方向连过去，每张多 1 点；死亡不在这里结算。
        private static void ChainFrom(Game game, Controller controller, IEntity source, TaskStack stack,
            Minion origin, int startId)
        {
            if (!(game.IdEntityDic[startId] is Minion start) || start.Zone != start.Controller.BoardZone ||
                start.Controller != origin.Controller) return;
            Minion[] board = start.Controller.BoardZone.Interactable;   // 结算时再读一次场上位置
            int originPosition = Array.IndexOf(board, origin);
            int startPosition = Array.IndexOf(board, start);
            if (originPosition < 0 || startPosition < 0 || Math.Abs(startPosition - originPosition) != 1) return;
            int direction = startPosition - originPosition;
            var context = new EffectContext(game, controller.Id, source.Id, stack: stack);
            for (int i = startPosition, amount = 3; i >= 0 && i < board.Length; i += direction, amount++)
                context.Damage(board[i].Id, amount);
        }
    }
}
