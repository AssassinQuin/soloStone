using System;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>死亡创建这一步（<see cref="Game.GraveYard"/>）先按血量标一遍。</summary>
    internal static class DeathCreationRules
    {
        // 出处：Hearthstone Wiki 的 Advanced rulebook（2026-12-13 读的页），Rule 4a：「then does the Death Creation Step (Looks for all
        // mortally wounded (0 or less Health)/pending destroy (hit with a destroy effect) Entities and kills them, removing them from
        // play simultaneously)」；「Mortally wounded: An Entity reduced to 0 or less Health/Durability this Phase.」
        // 引擎以前只给受过伤、或者被销毁效果点到的随从挂「待销毁」：猛虎之灵用 0 费法术召出来的 0/0 的虎、复活出来血量是 0 的随从
        // 就一直留在场上（2026-12-13 的 39,060 局里 11 局没打完，对局日志抓到的是「0 血还在场上」）。
        // 沉睡的随从不碰：Minion.ToBeDestroyed 的设值自己会跳过它。
        internal static void MarkWounded(Game game)
        {
            foreach (var player in new[] { game.Player1, game.Player2 })
                foreach (var minion in player.BoardZone)
                    if (minion.Health <= 0 && !minion.ToBeDestroyed)
                        minion.ToBeDestroyed = true;
        }
    }
}
