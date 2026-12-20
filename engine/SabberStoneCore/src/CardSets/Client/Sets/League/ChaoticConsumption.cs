using SabberStoneCore.Enchants;
using System;
using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 混乱吞噬（TTN_932，dbf 98030）：「消灭一个友方随从以消灭一个敌方随从。」
    /// 打出时先指定敌方随从（REQ_ENEMY_TARGET），然后经引擎的挂起选择在友方随从里挑祭品
    /// （对局外用 Game.GetPendingDecisions / TryAnswer 回答；没有友方随从就不挂选择，什么也不发生）。
    /// 选定后先消灭友方的祭品，再消灭打出时指定的敌方随从。敌方随从的编号记在打出法术实体的
    /// 私有标签上（引擎没有占用的 33100 段）；回答的续段里经 LeagueChoices.AnswerBySpell
    /// 拿回（选中的祭品、开选择的法术）这一对，Choice 本体那时已经被收走。
    /// 顺序：和零售客户端不同，它是同一次瞄准里选两个目标；引擎一次瞄准只有一个目标，这里近似成
    /// 「先指定敌方、再选友方」两步。
    /// </summary>
    internal static class ChaoticConsumption
    {
        internal const int DbfId = 98030;

        /// <summary>私有标签：打出时指定的敌方随从，记在本法术实体上。</summary>
        private const GameTag EnemyTarget = (GameTag)33100;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 bac7aa3b60fb）。
        [LeagueCard("TTN_932", 98030, Version = "bac7aa3b60fb")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            LeagueChoices.AnswerBySpell(card, Resolve);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) =>
        {
            if (t != null) s[EnemyTarget] = t.Id;
            int spellId = s.Id;   // 闭包只带实体号：快照/重试换了图，回答时在选中实体自己的图里解析
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                c.BoardZone.Interactable, chosen => Resolve(
                    (IPlayable)chosen.Controller.Game.IdEntityDic[spellId], chosen));
        });

        // 回答后的续段（AnswerBySpell 给回：祭品、开选择的法术）。先毁友方的祭品，再毁打出时指定的敌方随从。
        private static void Resolve(IPlayable spell, IPlayable chosen)
        {
            var controller = chosen.Controller;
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
