using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 规划狂人（VAC_444，dbf 108431）：3 费 3/3 的中立普通随从。
    /// 「战吼：从你的牌库中选择三张牌，将其按顺序置于牌库顶。」
    /// 规则出处（Hearthstone Wiki 的 Overplanner 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现。「选择」是引擎的 GENERAL 选择（LeagueChoices.PickExisting，选项是牌库里的
    /// 原实体，照现代逼视）；三次是排队的三个同型选择：战吼开第一次，之后每次回答的收尾里把
    /// 下一次选择排进当前回答的 Choice（Choice.AppendNext，Kazakus 配方那条引擎路）——原子链
    /// （StateTaskList.Chain）里连开两次选择是开不出来的：第二、三次 CreateChoice 会被
    /// 「已有未决选择」挡下，只剩一次选择，后面两次 Answer 扑空。每次答完把选中的那张换到
    /// 牌库顶（先选的最靠顶，下一次抽牌先抽到它；选过的顶部槽位从下一次的选项里去掉）。
    /// 牌库里不到三张就选剩下的，一张都没有就不开选择。已选张数记在打出随从自己的
    /// 私有标签上（31010 段一族，克隆安全、不下发客户端）。
    /// 打出后的触发按引擎的收尾闸（PlayTailRules）押着；本卡战吼的三次回答之间它就跑了
    /// （闸按「还有没有决定」判断）——声明的近似，实际牌面不依赖这个次序。
    /// </summary>
    internal static class Overplanner
    {
        internal const int DbfId = 108431;

        // 已选张数（私有标签，31010 段一族）。
        private const GameTag PicksMade = (GameTag)31014;

        [LeagueCard("VAC_444", DbfId, Version = "c925c66f7a26")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            LeagueChoices.AnswerBySpell(card, Resolve);
            card.Power = new Power { PowerTask = new CustomTask(Open) };
        }

        // 战吼只开第一次选择；第二、三次在每次回答的收尾（Resolve）里排队。
        private static void Open(SabberStoneCore.Model.Game g, Controller c, IEntity s, IPlayable t, TaskStack k)
        {
            var deck = c.DeckZone;
            if (deck.Count == 0) return;
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k),
                deck.GetAll().Take(deck.Count).ToArray(), chosen => { });
        }

        // 每次回答：选中的那张换到牌库顶（第 picks 张插在已排好的 picks-1 张下面），已选数 +1；
        // 还没选满三次且牌库里还有没选过的牌，就把下一次选择排进当前回答的 Choice
        // （ChoicePick 先跑 AfterChooseTask 再 TryPopNextChoice，排进队的那次正好接上；
        // 它的收尾也要是 Deliver，选项的原实体才走同一个 Resolve）。
        private static void Resolve(IPlayable source, IPlayable chosen)
        {
            var controller = chosen.Controller;
            var deck = controller.DeckZone;
            if (chosen.Zone != deck) return;
            int picks = source[PicksMade] + 1;
            source[PicksMade] = picks;
            deck.Remove(chosen);
            deck.Add(chosen, deck.Count - (picks - 1));
            if (picks >= 3) return;
            var remaining = deck.GetAll().Take(deck.Count - picks).ToArray();
            if (remaining.Length == 0) return;
            controller.Choice.AppendNext(remaining.Select(p => p.Id).ToList());
            controller.Choice.NextChoice.AfterChooseTask = LeagueChoices.Deliver;
            // PickExisting 给第一次的选项发的决策.offer 标记，排队的这一次照发（同一条记账）。
            foreach (var offer in remaining)
                offer[Actions.Generic.PrivateDecisionOfferTag] = controller.PlayerId;
        }
    }
}
