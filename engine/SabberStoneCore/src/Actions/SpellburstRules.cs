using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 法术迸发（Spellburst）：随从在场上时，它的控制者从手里打出的下一个法术结算完之后触发一次，只一次。
    /// 挂在随从的 Power.Trigger 上：进战场时激活，离场、被沉默时摘掉，触发一次自己摘掉。
    /// <para>规则（2026-12-12 查 Hearthstone Wiki 的 Spellburst、Triggered effect、Counterspell 三页）：</para>
    /// 只认从手里打出的法术，效果施放的不算（尤格萨隆、抽到即施放、奥秘换出来的）；在场上才算；法术结算完才触发，亡语排在它前面；
    /// 随从没活到那时候就不触发；被「对手施放法术后」的奥秘（压力板）打死是例外，照常触发；回手再打出、复活，是新的一张，重新算；
    /// 被沉默就没有了，包括用沉默法术沉默它：那一张法术自己也不触发（负责人 2026-12-12 定）；被法术反制反制的法术没有施放完，不触发也不消耗。
    /// <para>引擎里这几条不用在这里另写判断，各落在哪：</para>
    /// 「只认手里打出的」：AFTER_CAST 事件只在 Actions/PlayCard 的 PlaySpell 里发出，效果施放（Actions/CastSpell）没有这个事件。<br/>
    /// 「在场上才算」：触发默认只在进战场时激活（BoardZone），手里、牌库里不激活。<br/>
    /// 「结算完才触发」和「没活到就不触发」：法术的任务和死亡结算都完了才发事件（FinishSpellPlay），随从进了墓地，它的触发跟着摘掉。<br/>
    /// 「奥秘的例外」：这类奥秘也是 AFTER_CAST、来源是对手，和法术迸发在同一个事件里排队，随从到死亡结算才离场，法术迸发的任务照常跑。<br/>
    /// 「法术反制」：反制走的那条路把这一轮已经校验过的触发都作废了（PlayCard 的 OnCastSpellTrigger，奥秘那头做的），
    /// 法术迸发的触发没有被消耗，下一个法术照常触发。
    /// </summary>
    internal static class SpellburstRules
    {
        /// <summary>卡表里法术迸发的标签（GameTag 1427）。触发过以后标签留着：真实游戏里随从保留这个没有作用的关键字，有没有法术迸发看触发还在不在。</summary>
        internal const GameTag Tag = (GameTag)1427;

        /// <summary>法术迸发的触发：自己人施放的法术，法术结算完之后跑 task，跑一次就摘掉。</summary>
        internal static Trigger Trigger(ISimpleTask task) => new Trigger(TriggerType.AFTER_CAST) {
            TriggerSource = TriggerSource.FRIENDLY,
            RemoveAfterTriggered = true,
            SingleTask = task
        };
    }
}
