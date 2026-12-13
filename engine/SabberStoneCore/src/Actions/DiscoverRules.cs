using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Tasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 「在你发现一张牌后」（After you Discover a card）：发现完成——玩家把发现给的三张牌选定了一张——时的事件
    /// （TriggerType.AFTER_DISCOVER），带着选中的那张牌。规则出处（Hearthstone Wiki，2026-12-13 下载原页读过）：
    /// <list type="bullet">
    /// <item>Discover 页 Notes:「Players cannot choose not to take one of the cards offered by a Discover effect.
    /// They must choose one of the options.」——每次发现玩家必须选定一张，事件一次发现恰好发一次。</item>
    /// <item>游侠斥候页 Notes:「As well as generating copies of Discovered cards that are generated, this card functions
    /// with all types of Discovers. Essentially, if a card says "Discover" and the player picks a card, Rangari Scout
    /// generates a copy of that card.」——「发现」不限选完进手牌的那一种：页面的三个例子里有选完施放的
    /// （Tortollan Primalist）、选完进奥秘区的（Beaststalker Tavish），Discover 页的 Functionality 里还有选完直接上战场的
    /// （Free From Amber）——都算，都发。</item>
    /// <item>补丁 31.6.0.216423（2025-02-18）：「Fixed a bug where summoning Rangari Scout with a Discover effect
    /// (like Eternal Servitude) would result in Scout immediately getting a copy of itself.」——选中的牌就是随从自己
    /// （被这个发现召出来）时，不给自己复制；这一条是随从任务里的判断（Sets/League/GDB_841.cs），规则类不点名卡牌。</item>
    /// </list>
    /// 引擎里各条落在哪：
    /// 事件只在发现完成的那一处发——<see cref="DiscoverRealRules.Completed"/>（DiscoverRealRules.Completed(Controller, IPlayable)），
    /// 四路完成都收口在它：打出的发现选完进手/上战场/直接施放（Actions/Choose 的 ChoicePick、Model/Events/ResolutionScheduler
    /// 的 ResumeEffect）、牌库「留全部」的发现（DiscoverTask 的 keep-all、SpecificTask 的兽群三选）——引擎不认卡牌 ID。
    /// 非发现的选择（ChooseOne、换牌）没有 HistoryDiscoverId，Completed 不被调，事件不发。
    /// 「刷新」的伪发现（JAIL_319 的 IsRefresh）在两个打出/续接调用点已经被排除，到不了这里。
    /// 进手的时机照零售（Discover 页 Notes:「The card chosen by the Discover effect is not placed in your hand until the
    /// end of the current Sequence」）：事件在选定那一刻发，选中的牌到结算段末尾才进手——所以「发现后给一张复制」的触发
    /// 拿到的复制先于选中的那张进手；手牌在这一段里被填满时选中的牌按原路被烧（同一句 Notes 的例子）。
    /// </summary>
    internal static class DiscoverRules
    {
        /// <summary>「在你发现一张牌后」的触发：「你」是发现的人——EventSource 记发现者（FRIENDLY_EVENT_SOURCE 按
        /// 它判，选中的牌是对面的也算你的发现：癫狂公爵西塔尔选对面的那张，游侠斥候页 Notes 说
        /// 「if a card says "Discover" and the player picks a card, Rangari Scout generates a copy of that card」）；
        /// task 里的 target 是选中的那张牌。</summary>
        internal static Trigger AfterDiscover(ISimpleTask task) => new Trigger(TriggerType.AFTER_DISCOVER)
        {
            TriggerSource = TriggerSource.FRIENDLY_EVENT_SOURCE,
            SingleTask = task
        };

        /// <summary>发现完成，发一次 AFTER_DISCOVER（写法同 TitanRules.Use 的「用了技能之后」：事件自己的队列里结算）。
        /// 没有人听就不动队列：场上没有「在你发现一张牌后」的卡时，发现完成的路径和从前一字不差。
        /// 事件的窗口里 CurrentEventData.EventSource 是发现者（上面的「你」），EventTarget 是选中的那张。</summary>
        internal static void Complete(Controller c, IPlayable chosen)
        {
            var game = c.Game;
            if (!game.TriggerManager.Events.HasSubscribers<AfterDiscoverEvent>()) return;
            game.TaskQueue.StartEvent();
            var previousEvent = game.CurrentEventData;
            game.CurrentEventData = new EventMetaData(c.Hero, chosen);
            try
            {
                game.TriggerManager.OnAfterDiscoverTrigger(chosen);
                game.ProcessTasks();
                game.DeathProcessingAndAuraUpdate();
            }
            finally
            {
                game.CurrentEventData = previousEvent;
                game.TaskQueue.EndEvent();
            }
        }
    }
}
