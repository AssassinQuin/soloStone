// 混乱吞噬（TTN_932）先锁定敌方随从，再由挂起选择确定友方祭品。
using SabberStoneCore.Enchants;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ChaoticConsumption
    {
        internal const int DbfId = 98030;

        /// <summary>私有标签：打出时指定的敌方随从，记在本法术实体上。</summary>
        private const GameTag EnemyTarget = (GameTag)33100;

        [LeagueCard("TTN_932", 98030, Version = "bac7aa3b60fb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable(CanSacrifice);
            LeagueChoices.AnswerBySpell(card, Resolve);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 友方目标由选择界面处理，须显式应用法术目标限制。
        private static bool CanSacrifice(Minion minion) => !minion.IsDead && !minion.CantBeTargetedBySpells;

        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
        {
            if (t != null) s[EnemyTarget] = t.Id;
            int spellId = s.Id;   // 闭包只带实体号：快照/重试换了图，回答时在选中实体自己的图里解析
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                c.BoardZone.Interactable.Where(CanSacrifice).ToArray(), chosen => Resolve(
                    (IPlayable)chosen.Controller.Game.IdEntityDic[spellId], chosen));
        });

        // 回答后的续段（AnswerBySpell 给回：祭品、开选择的法术）。先毁友方的祭品，再毁打出时指定的敌方随从。
        private static void Resolve(IPlayable spell, IPlayable chosen)
        {
            // 任务链初次运行时还带着敌方目标。只有回答选择时传来的友方实体才能启动结算。
            var controller = spell.Controller;
            if (chosen.Controller != controller || chosen is not Minion sacrifice || !CanSacrifice(sacrifice)) return;
            var game = controller.Game;
            if (chosen.Zone != controller.BoardZone) return;
            var context = new EffectContext(game, controller.Id, spell.Id, chosen.Id);
            context.Destroy(chosen.Id);
            int enemyId = spell[EnemyTarget];
            if (enemyId > 0 && game.IdEntityDic[enemyId] is Minion enemy && enemy.Zone == enemy.Controller.BoardZone)
                context.Destroy(enemyId);
        }
    }
}
