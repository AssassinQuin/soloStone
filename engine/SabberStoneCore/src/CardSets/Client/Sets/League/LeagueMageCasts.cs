using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    /// <summary>
    /// 「施放一张法术定义」的共用办法（灰贤鹦鹉的重复、魔法智慧之球的施放、TOY_373t 的回合结束
    /// 施放）：按 CastRandomSpellTask 的路子建法术实体、可选先挑一个合法目标，然后经 EffectContext
    /// 的 CastSpell 走效果施放（Effect 口径进施放历史），法术自己挂起的选择用游戏的随机源作答。
    /// </summary>
    internal static class LeagueMageCasts
    {
        /// <summary>
        /// 施放 <paramref name="definition"/>。<paramref name="candidateIds"/> 给目标候选（通常给敌方
        /// 角色，实现「尽可能以敌人为目标」）。候选里挑不到合法目标、而这张法术又必须指定目标时，改在它的全部
        /// 合法目标里挑（「尽可能」：敌人挑不了就挑得到谁是谁）；一个都没有，法术落空（引擎对自动施放的既有处理）。
        /// 不能空手施放：用到目标的任务会拿不到目标（冰锥术取目标的相邻随从时直接抛异常，2026-12-11 冒烟局种子 17）。
        /// 返回是否施放了。
        /// </summary>
        internal static bool Cast(Game game, Controller controller, IEntity source, Card definition,
            IEnumerable<int> candidateIds = null)
        {
            var spell = (Spell)Entity.FromCard(controller, definition);
            var ctx = new EffectContext(game, controller.Id, source.Id, null, new TaskStack());
            int? targetId = ctx.RandomLegalTarget(spell.Id, candidateIds);
            if (targetId == null && candidateIds != null && definition.MustHaveTargetToPlay)
                targetId = ctx.RandomLegalTarget(spell.Id);
            Choice choiceTemp = controller.Choice;
            controller.Choice = null;
            game.TaskQueue.StartEvent();
            try
            {
                ctx.CastSpell(spell.Id, HistoryCastKind.Effect, targetId);
                game.DeathProcessingAndAuraUpdate();
            }
            finally { game.TaskQueue.EndEvent(); }

            // 法术自己挂起的选择（发现之类）用游戏的随机源作答，照 CastRandomSpellTask。
            while (controller.Choice != null)
            {
                game.TaskQueue.StartEvent();
                Generic.ChoicePick.Invoke(controller, game, controller.Choice.Choices.Choose(game.Random));
                game.ProcessTasks();
                game.TaskQueue.EndEvent();
                game.DeathProcessingAndAuraUpdate();
            }
            controller.Choice = choiceTemp;
            return true;
        }

        /// <summary>敌方角色的实体号（英雄加不在休眠的随从），给「尽可能以敌人为目标」的候选。</summary>
        internal static int[] EnemyCandidates(Controller controller) =>
            controller.Opponent.BoardZone.Interactable.Select(m => m.Id)
                .Append(controller.Opponent.Hero.Id).ToArray();

        /// <summary>本玩家本局亲手施放、结算完成的施放记录。</summary>
        internal static IReadOnlyList<SpellCastFact> PlayerCasts(Controller controller) => controller.Game
            .HistoryFacts.Query.Casts()
            .Where(f => f.ControllerId == controller.Id && f.CasterKind == HistoryCastKind.Player
                && f.Outcome == HistoryCastOutcome.Completed && f.DefinitionKnown
                && f.Definition.ReadDefinition().Type == CardType.SPELL)
            .ToList();
    }
}
