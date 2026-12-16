using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 「在现有的几张牌里选一张」（液压压裂、粘液虚空之室，T2 任务 4）。
    /// 选择是引擎自己的 GENERAL 选择：Options() 里的 ChooseTask 和 GetPendingDecisions()/TryAnswer()
    /// 都看得见、答得了；选项直接用原实体（照 Core2026 的 Tracking：现代逼视直接给牌库实体），
    /// 附魔和费用变化都还在原实体上，抽上来/弃掉的是原来那个，它自己的触发照发。
    /// 回答的收尾走 Choice.AfterChooseTask = <see cref="Deliver"/>：它按出牌的卡把选中的原实体
    /// 交给 <see cref="AnswerBy"/> 登记的回调。Deliver 是定义级任务，两张卡的 Power 图里都有它，
    /// 快照注册表认识；跨进程读回的快照也能答（回调在模块加载时就已经登记）。
    /// </summary>
    internal static class LeagueChoices
    {
        // 回答回调按卡登记：Configure 里登记一次，PickExisting 再把传进来的回调写一遍（同一份，幂等）。
        // 回调闭包不许捕获图内对象（controller、实体、区域）：登记表是静态的，快照/重试换了图（CloneExact）之后
        // 继承的选择会在新图里被作答，旧图的闭包配新图的实体就被区域的属主检查挡下（2026-12-16，GoneFishin，
        // 三局真实记录卡死）。要带就带实体号，回答时从选中实体的图里解析（chosen.Controller.Game.IdEntityDic）。
        private static readonly ConcurrentDictionary<int, Action<IPlayable>> Answers = new();
        // 只要“选中的实体 + 开选择的源实体”两样的卡走这一本（混乱吞噬：源是法术，祭品敌方的编号记在它身上）。
        private static readonly ConcurrentDictionary<int, Action<IPlayable, IPlayable>> SpellAnswers = new();

        /// <summary>Configure 里登记本卡的回答回调（模块加载即登记，跨进程读回的快照也能作答）。</summary>
        internal static void AnswerBy(Card card, Action<IPlayable> chosen) => Answers[card.AssetId] = chosen;

        /// <summary>同 AnswerBy，回调多拿一个开选择的源实体（选择已被收走时，源只能从续段的来源拿）。</summary>
        internal static void AnswerBySpell(Card card, Action<IPlayable, IPlayable> chosen) => SpellAnswers[card.AssetId] = chosen;

        // 卡面说「发现」的卡在 Configure 里声明（DiscoverPick）：PickExisting 开出的选择按发现记
        // （HistoryDiscoverId），答完由引擎的发现收口（DiscoverRealRules.Completed）发「在你发现一张牌后」。
        // 出处（Hearthstone Wiki 的 Discover 页 Notes、游侠斥候页 Notes，2026-12-13 读过原页）：卡面写着
        // 「Discover」的选择就是发现，不限选完进手牌的那一种。league-discover-event 这个 proof 的完整性扫描
        // 拿这份声明核对（Power 图里看不见 CustomTask 里的开选择）。
        private static readonly HashSet<int> DiscoverPicks = new HashSet<int>();

        /// <summary>Configure 里声明本卡的选择是发现（同 AnswerBy 的登记写法，一张卡声明一次）。</summary>
        internal static void DiscoverPick(Card card) => DiscoverPicks.Add(card.AssetId);

        /// <summary>league-discover-event 的扫描问这一张：卡的选择是否声明为发现。</summary>
        internal static bool MarksDiscover(Card card) => DiscoverPicks.Contains(card.AssetId);

        /// <summary>声明过的卡（league-discover-event 的扫描反方向核对：声明只给卡面说「发现」的卡）。</summary>
        internal static IReadOnlyCollection<int> DeclaredDiscoverPicks => DiscoverPicks;

        /// <summary>
        /// 开「在现有实体里选一张」的选择。offers 为空：返回 false，什么都不做，卡面其余效果照做；
        /// 否则选择挂起，返回 true，等玩家回答（挂着期间没有别的效果会跑），调用方随后把抽牌之类的
        /// 其余效果交给回答后的回调处理。
        /// </summary>
        internal static bool PickExisting(EffectContext ctx, IReadOnlyList<IPlayable> offers, Action<IPlayable> chosen)
        {
            if (offers.Count == 0) return false;
            var game = offers[0].Game;
            var controller = game.ControllerById(ctx.ControllerId);
            var source = (IPlayable)game.IdEntityDic[ctx.SourceId];
            Generic.CreateChoice.Invoke(controller, source, ChoiceType.GENERAL, ChoiceAction.STACK,
                offers.Select(p => p.Id).ToList());
            foreach (int id in controller.Choice.Choices)
                game.IdEntityDic[id][Generic.PrivateDecisionOfferTag] = controller.PlayerId;
            controller.Choice.AfterChooseTask = Deliver;
            Answers[source.Card.AssetId] = chosen;
            // 声明为发现的卡（DiscoverPick）：这一次选择按发现记，答完发「在你发现一张牌后」。
            if (DiscoverPicks.Contains(source.Card.AssetId)) controller.Game.Facts.MarkDiscover(controller.Choice);
            return true;
        }

        /// <summary>
        /// 收尾任务：玩家回答后 ChoicePick 把选中的实体作为 target 送进来，按卡交给登记的回调。
        /// 链上空跑（效果步骤的下一步，还没回答时 target 为 null）直接跳过。
        /// </summary>
        internal static readonly ISimpleTask Deliver = new CustomTask((g, c, s, t, k) =>
        {
            if (t == null) return;
            if (SpellAnswers.TryGetValue(s.Card.AssetId, out var spellAnswer)) { spellAnswer((IPlayable)s, t); return; }
            if (Answers.TryGetValue(s.Card.AssetId, out var answer)) answer(t);
        });
    }
}
