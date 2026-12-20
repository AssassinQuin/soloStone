using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 荣誉击杀（Honorable Kill，Alterac Valley 的关键词）。规则出处（Hearthstone Wiki 的 Honorable Kill 页，
    /// 2026-12-13 下载原页读过）：导语「Honorable Kill triggers when a minion or spell deals exact damage required
    /// to kill a character, during the owner's turn.」；备注三条：「Overkilling a character will not trigger
    /// Honorable Kill.」（过度击杀不触发）、「Honorable Kill also triggers when you reduce a hero to zero
    /// health.」（英雄被正好打到 0 也触发）、「When an Honorable Kill minion or hero with an equipped Honorable Kill
    /// weapon has met requirements to trigger but it is about to die (would have 0 or less health after combat), its
    /// Honorable Kill will still trigger first.」（自己要死时荣誉击杀先触发——它在战斗里自己的那一下就判，先于死亡结算）。
    /// <para>判定在伤害结算这一处做（<c>Character.TakeDamage</c>，引擎已在这里判 Overkill 这个同类关键词），
    /// 每个受击目标各判一次：来源带荣誉击杀的任务（自己的 <c>Card.HonorableKillTask</c>，或「你的随从拥有」
    /// 授予的，见 <see cref="TaskOf"/>）、在来源控制者的回合、这一下把目标
    /// 正好打到 0（英雄是护甲和生命一起刚好用完；打到负值是过度击杀，不触发）。任务由结算处入队：来源（带
    /// 荣誉击杀的那张牌的实体）、它的控制者、被这一下打死的目标一起给出。</para>
    /// <para>读法（页面上没有明写，按 Overkill 的既有口径）：比关键词先跑的伤害反应若把目标治疗回 0 以上，
    /// 就不算这一下打死；已经在 0 的角色再挨打是负值，一样不触发。带有荣誉击杀的来源打到多个目标时，结算
    /// 本来就是逐个角色过 TakeDamage 的，各判各的。</para>
    /// </summary>
    internal static class HonorableKillRules
    {
        /// <summary>
        /// 「你的随从拥有"荣誉消灭：…"」（E34，空军指挥官穆维里克 AV_293）的授予声明：授予者的卡在自己的文件里
        /// 声明授给每个友方随从的那个荣誉击杀任务。授予的关键词标签（HONORABLE_KILL）走它自己的光环
        ///（AV_293 的 Aura(AuraType.BOARD, "AV_293e")，AV_293e 的 Enchant 只做标签）；这一条只挂任务，
        /// 伤害结算处由 <see cref="TaskOf"/> 问到。
        /// </summary>
        internal static void DeclareGrant(Card grantor, Tasks.ISimpleTask task) => grantor.HonorableKillGrantTask = task;

        /// <summary>
        /// 这一击的荣誉击杀任务：来源的卡自己声明的优先；没有时是「你的随从拥有」的授予——来源是随从、带着
        /// 授予的关键词标签（HONORABLE_KILL，光环在授才在；被授予者被沉默，光环按次重挂，wiki Silence 页
        /// 2026-12-20 读过：「Silencing a target will only remove currently active effects.」持续授予不再来的
        /// 只有沉默授予者本身），并且它的控制者场上有一个未沉默的授予者。多个授予者只此一家时取先找到的；
        /// 授予的语义跟伤害上限一条路（Actions/DamageCapRules.HeroCap）：在场未沉默才有效。
        /// </summary>
        public static Tasks.ISimpleTask TaskOf(IPlayable source)
        {
            var own = source?.Card?.HonorableKillTask;
            if (own != null) return own;
            if (source is not Minion minion || minion.Controller == null) return null;
            if (minion[GameTag.HONORABLE_KILL] != 1) return null;
            foreach (Minion grantor in minion.Controller.BoardZone.Interactable)
            {
                if (grantor.IsSilenced || grantor.IsDead) continue;
                Tasks.ISimpleTask granted = grantor.Card.HonorableKillGrantTask;
                if (granted != null) return granted;
            }

            return null;
        }

        /// <summary>
        /// 这一下伤害是不是荣誉击杀：来源带荣誉击杀的任务（自己的或被授予的，<see cref="TaskOf"/>）、在来源控制者的回合、
        /// 受这一下之前还活着、这一下正好把目标打到 0。
        /// 已经在 0 的角色再挨一下没掉血（0 点伤害）不算——「正好打死」说的是这一下。
        /// </summary>
        public static bool Matches(IPlayable source, ICharacter target, Controller currentPlayer, bool wasAlive) =>
            TaskOf(source) != null
            && source.Controller == currentPlayer
            && wasAlive
            && target.Health == 0;
    }
}
