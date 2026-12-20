using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 狂乱（YOP_006）：「选择一个敌方随从。它随机攻击随从，直至死亡。」
    /// 每一轮从两边场上的其他随从里随机挑一个（含自己的随从、不含自己），照幕后写生人
    /// （Titanographer Osk）的强制攻击写法结算：AttackTask 以攻击者为 source、防守者为 target，
    /// 死亡结算走 AttackBlock 自己的那一轮。官方上限是 30 轮（wiki），到轮数或攻击者死了就停。
    /// 两边都没有其他随从时一次也不攻击。
    /// </summary>
    internal static class Hysteria
    {
        internal const int DbfId = 61944;
        private const int WaveLimit = 30;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 8ae55cac0c1f）。
        [LeagueCard("YOP_006", 61944, Version = "8ae55cac0c1f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });
            card.Power = new Power { PowerTask = new CustomTask(Rampage) };
        }

        private static void Rampage(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion attacker) || attacker.Zone != attacker.Controller.BoardZone) return;
            for (int wave = 0; wave < WaveLimit; wave++)
            {
                if (attacker.IsDead || attacker.Zone != attacker.Controller.BoardZone || attacker.IsDormant) return;
                var others = game.Player1.BoardZone.Interactable.Concat(game.Player2.BoardZone.Interactable)
                    .Where(m => m != attacker).ToArray();
                if (others.Length == 0) return;
                var defender = others[game.Random.Next(others.Length)];
                game.OnRandomHappened(true);
                new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, attacker.Controller, attacker, defender, stack);
            }
        }
    }
}
