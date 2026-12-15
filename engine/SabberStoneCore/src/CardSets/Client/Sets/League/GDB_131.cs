using System;
using System.Linq;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 维伦，流亡者领袖（GDB_131，dbf 111306）：7 费 7/7 的中立传说随从，德莱尼。卡表文本「嘲讽。亡语：触发你在本局对战中
    /// 使用过的所有其他德莱尼的战吼和亡语。」
    /// 规则出处（Hearthstone Wiki 的 Velen, Leader of the Exiled 页，2026-12-14 下载原页读过）：卡面「Taunt. Deathrattle:
    /// Trigger the Battlecries and Deathrattles of all other Draenei you played this game.」；补丁记录里没有卡面改动。
    /// Notes（同页）：「For Battlecries, "this minion" refers to Velen.」——重触发的战吼里「这个随从」指维伦（来源传维伦）；
    /// 「For Deathrattles, "this minion" refers to the original minion.」——重触发的亡语里指原来那只（来源传按该卡牌定义
    /// 新建的实体）。「你使用过的」从对局历史的出牌记录里来（HistoryFacts.Query.Plays，不开 History 也在记）；
    /// 同一张德莱尼用过两次只触发一次（Notes 说的是「all other Draenei」，按卡牌身份去重——页面上没有备注，
    /// 这是最直接的读法）；顺序按打出的先后；维伦自己不算。
    /// 近似：需要指定目标的战吼没有出处说重触发时目标怎么选，这里不选目标直接触发（任务里要目标的自会停）。
    /// </summary>
    internal static class VelenLeaderOfTheExiled
    {
        internal const int DbfId = 111306;

        [LeagueCard("GDB_131", DbfId, Version = "c3a68dd9eb7e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    // 行为要查活卡（快照的 Materialize 只有数值没有 Power）：按 dbf 回注册表拿。
                    var draenei = game.HistoryFacts.Query.Plays()
                        .Where(f => f.ControllerId == controller.Id && f.DbfId != DbfId)
                        .Select(f => Cards.FromAssetId(f.DbfId))
                        .Where(c => c != null && c.Type == CardType.MINION && c.IsRace(Race.DRAENEI))
                        .Distinct()
                        .ToArray();
                    foreach (Card draeneiCard in draenei)
                    {
                        // 战吼：「这个随从」指维伦（页面 Notes）。
                        var state = draeneiCard.Power?.PowerTask?.Process(game, controller, source, null, stack);
                        // 亡语：「这个随从」指原来那只（页面 Notes）：来源传按它的定义新建的实体。
                        if (draeneiCard.Power?.DeathrattleTask != null)
                        {
                            var original = Entity.FromCard(controller, draeneiCard);
                            draeneiCard.Power.DeathrattleTask.Process(game, controller, original, null, stack);
                        }
                    }
                })
            };
        }
    }
}
