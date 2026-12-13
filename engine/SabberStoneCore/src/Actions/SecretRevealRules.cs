using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 「奥秘不会被揭示」（Secrets can't be revealed）。规则出处（Hearthstone Wiki，2026-12-13 下载原页读过）：
    /// <list type="bullet">
    /// <item>
    /// Tight-Lipped Witness 页（页面没有 Notes，它注的那条推文只是风味，没有规则）：卡面「Secrets can't be
    /// revealed.」；卡表行带 AURA=1（持续的，随从在场就有效）。
    /// </item>
    /// <item>
    /// Secret 页导语：「A Secret is a spell card that is cast normally but has a delayed, hidden effect, which only
    /// takes place when a specific event occurs. When a Secret is played, a Secret icon appears in the hero zone on the
    /// caster's portrait, but the name and details of the Secret are not revealed to the opponent until the card is
    /// activated by its hidden condition.」——翻开发生在「被隐藏条件激活」的那一刻；激活不发生，就没有翻开。
    /// </item>
    /// <item>
    /// Secret 页 Notes（一个事件的发生了、效果却起不来时奥秘会怎样）：「In such cases, the Secret will simply remain
    /// in place without taking effect, revealing itself, or giving any indication that its trigger condition was
    /// met.」——不生效、不翻开、原地留着（引擎对激活不了的秘密本来就是这个处理，Model/TaskProcessor 的
    /// DiscardUnfiredSecret 只管 history）。
    /// </item>
    /// </list>
    /// <para>
    /// 闸门在哪里：奥秘的激活有两处判定，两处都问 <see cref="RevealBlocked"/>——触发任务派发处
    /// （<c>Triggers/Trigger.Process</c>，秘密自己的任务里才有翻开，ComplexTask.Secret 的 REVEALED + 进墓地）和反制
    /// 判定处（<c>Actions/CounterRules.First</c>，反制型的秘密）。判定点在激活那一刻，不是序列开始装填那一刻：打出
    /// 随从的序列先装填再跑战吼，证人在序列中途进场也拦，中途离场就不拦。打出秘密、把秘密移进秘密区不算激活，不拦；
    /// 卡面没有写「你的」，双方的奥秘都拦（包括自己的）。休眠（Dormant）的随从不算在场上（Interactable 的口径）。
    /// </para>
    /// </summary>
    internal static class SecretRevealRules
    {
        /// <summary>
        /// 场上（任一方）有一张声明了「奥秘不会被揭示」的随从时为 true：双方的奥秘都不激活、不翻开，奥秘留在秘密区。
        /// 沉默了的随从不算：卡表把它标成光环（AURA），沉默摘光环（2026-12-13 主会话补，规则场景钉在 secret-reveal）。
        /// </summary>
        public static bool RevealBlocked(Game game) =>
            game.Player1.BoardZone.AnyInteractable(Blocks) || game.Player2.BoardZone.AnyInteractable(Blocks);

        private static bool Blocks(Minion minion) => minion.Card.SecretsCantBeRevealed && !minion.IsSilenced;
    }
}
