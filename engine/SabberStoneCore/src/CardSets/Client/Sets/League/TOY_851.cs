using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 无底玩具箱（TOY_851，dbf 104665）：2 费德鲁伊奥术法术。卡表文本「从你的牌库中发现一张牌。如果你
    /// 拥有法术伤害，复制发现的牌。」英文「Discover a card from your deck. If you have Spell Damage,
    /// copy it.」
    /// 规则出处（Hearthstone Wiki 的 Bottomless Toy Chest 页，2026-12-15 下载原页读过）：补丁记录里功能的
    /// 改动一条也没有，唯一一条是 30.4.0.206605（2024-09-10）的发亮 bug 修复（「Fixed a bug where Bottomless
    /// Toy Chest sometimes lacked its yellow glow, despite having its extra effect active」）；完整标签
    /// DISCOVER=1 SPELLPOWER=1 SPELL_SCHOOL=1；Wiki mechanics 是 Copy / Discover / Generate / Put into hand。
    /// 发现的对象是牌库内容（不是离线池）：LeagueChoices.PickExisting 用 DeckZone 的原实体开选择（同和善的
    /// 银行职员 WW_384），同名的两张算一个选项，最多三个选项（不足给现有的张数），牌库空就不开选择、什么也
    /// 不发生；回答的收尾把选中的那张抽上来（Generic.Draw——没选中的留在牌库原位；页面上没有写没选中的
    /// 去处，原地不动是读法，报告记了）。「如果你拥有法术伤害」在发现完成的那一刻问
    /// （Controller.CurrentSpellPower > 0：场上随从、英雄、控制者光环的 SPELLPOWER 合计；选择挂着时局面
    /// 不动，和打出那一刻同值）；复制是一张新实体（Entity.FromCard + Generic.AddHandPhase），手牌满照原路
    /// 烧掉。卡面说「发现」：LeagueChoices.DiscoverPick 登记，答完发「在你发现一张牌后」。
    /// </summary>
    internal static class BottomlessToyChest
    {
        internal const int DbfId = 104665;

        [LeagueCard("TOY_851", DbfId, Version = "622e6194bef3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 卡面说「Discover」：现有实体选择按发现记（league-discover-event 的扫描核对）。
            LeagueChoices.AnswerBy(card, Resolve);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = StateTaskList.Chain(OpenChoice, LeagueChoices.Deliver) };
        }

        // 牌库里发现一张（任意类型）：同名的两张算一个选项，最多三个选项，牌库空不开选择。
        private static readonly ISimpleTask OpenChoice = new CustomTask((g, c, s, t, k) => {
            var cards = c.DeckZone.GroupBy(p => p.Card.Identity).Select(group => group.ToList()).ToList();
            if (cards.Count == 0) return;
            var offers = DiscoverRealRules.Take(cards, 3, g)
                .Select(group => group.Count == 1 ? group[0] : group[g.Random.Next(group.Count)]).ToList();
            LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k), offers, Resolve);
        });

        // 回答的收尾：选中的那张抽上来；有法术伤害就再把一张它的复制加进手牌（手牌满照原路烧掉）。
        private static void Resolve(IPlayable chosen)
        {
            var controller = chosen.Controller;
            if (chosen.Zone.Type == Zone.DECK) Generic.Draw(controller, chosen);
            if (controller.CurrentSpellPower > 0)
                Generic.AddHandPhase(controller, Entity.FromCard(controller, chosen.Card));
        }
    }
}
