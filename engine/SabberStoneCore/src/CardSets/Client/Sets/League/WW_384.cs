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
    /// 和善的银行职员（WW_384，dbf 101955）：3 费 2/4 的牧师随从。卡表文本「战吼：从你的牌库中发现一张
    /// 法术牌。快枪：改为从敌方牌库。」英文「Battlecry: Discover a spell from your deck. Quickdraw:
    /// Enemy deck instead.」
    /// 规则出处（Hearthstone Wiki 的 Benevolent Banker 页，2026-12-15 下载原页读过）：卡面即全部，补丁记录
    /// 只有 28.0.0.189017（2023-11-07）「Added.」，页面没有备注一节；完整标签 BATTLECRY=1 DISCOVER=1
    /// QUICKDRAW=1；Wiki mechanics 是 Battlecry / Discover / Put into hand / Quickdraw / Steal——发现的
    /// 那张进手牌（从牌库里抽走），快枪时是「偷」对面的。
    /// 发现的对象是牌库内容（不是离线池）：LeagueChoices.PickExisting 用 DeckZone 的原实体开选择（探底
    /// TSC_916 同一条路），同名的两张算一个选项，最多三个选项（不足给现有的张数），牌库里没有法术就不开
    /// 选择、什么也不发生；回答的收尾把选中的那张抽上来（Generic.Draw——没选中的留在牌库原位；页面上没有
    /// 写没选中的去处，原地不动是这里的读法，报告记了）。卡面说「发现」：LeagueChoices.DiscoverPick 登记，
    /// 答完发「在你发现一张牌后」。快枪判定 KeywordRules.Quickdraw（这张牌是这一回合进的手牌，且是从手里
    /// 打出的）在战吼那一刻问，回答收尾抽哪边的牌库在开选择时就定下。
    /// </summary>
    internal static class BenevolentBanker
    {
        internal const int DbfId = 101955;

        [LeagueCard("WW_384", DbfId, Version = "c8a29543070b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 卡面说「Discover」：现有实体选择按发现记（league-discover-event 的扫描核对）。
            // 回答走 AnswerBySpell：收尾要从开选择的源实体拿发现者（选中的那张在谁的牌库里都判不出发现者——
            // 敌方牌库里的牌也在「它自己主人的牌库」里）。
            LeagueChoices.AnswerBySpell(card, DrawChosen);
            LeagueChoices.DiscoverPick(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                // 快枪：改为从敌方牌库。判定在战吼那一刻（KeywordRules.Quickdraw）。
                bool quickdraw = KeywordRules.Quickdraw((IPlayable)s);
                var deck = (quickdraw ? c.Opponent : c).DeckZone;
                var spells = deck.Where(p => p.Card.Type == CardType.SPELL)
                    .GroupBy(p => p.Card.Identity).Select(group => group.ToList()).ToList();
                if (spells.Count == 0) return;
                var offers = DiscoverRealRules.Take(spells, 3, g)
                    .Select(group => group.Count == 1 ? group[0] : group[g.Random.Next(group.Count)]).ToList();
                LeagueChoices.PickExisting(new EffectContext(g, c.Id, s.Id, t?.Id, k), offers, _ => { });
            }) };
        }

        // 回答的收尾：选中的那张原实体抽上来（发现的牌进手牌）。自己的牌库走 Draw 的原路；
        // 敌方牌库的走 DrawFrom——跨玩家抽牌在那里改写 controller（Wiki mechanics 的 Steal：偷来的从此是我的牌）。
        private static void DrawChosen(IPlayable source, IPlayable chosen)
        {
            if (chosen.Zone.Type != Zone.DECK) return;
            Generic.Draw(source.Controller, chosen);
        }
    }
}
