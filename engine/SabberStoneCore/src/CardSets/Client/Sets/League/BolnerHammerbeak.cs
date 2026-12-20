using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 伯尔纳·锤喙（SW_115）：「在你使用一张战吼随从牌后，重复一次本回合使用的第一个战吼。」
    /// 触发是引擎的 AFTER_PLAY_MINION（打完整个出牌块、战吼结算完之后才发，sender 是刚打出的随从）。
    /// 「本回合第一个战吼」记在伯尔纳自己身上的两个私有标签（32322 回合号、32323 卡牌资产号，
    /// 接 ChillinVoljin/SisterSvalna 的联赛私有标签段）；每个战吼随从打完都重演那一个
    /// （LeagueBattlecry.Replay，挂起的选择自动答）。
    /// 近似：伯尔纳上场之前本回合打过的战吼不回补（出牌历史没有回合号，分不出来）。
    /// </summary>
    internal static class BolnerHammerbeak
    {
        internal const int DbfId = 64774;

        /// <summary>本回合第一个战吼发生时的回合号（伯尔纳自己的私有标签）。</summary>
        private const GameTag FirstBattlecryTurn = (GameTag)32322;
        /// <summary>本回合第一个战吼的卡牌资产号。</summary>
        private const GameTag FirstBattlecryAsset = (GameTag)32323;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 836691a4d5ea）。
        [LeagueCard("SW_115", 64774, Version = "836691a4d5ea")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(RepeatFirstThisTurn)
                }
            };
        }

        private static void RepeatFirstThisTurn(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            // 触发的 sender 是刚打出的随从；它得真是个战吼随从。
            if (!(t is Minion played) || played.Card[GameTag.BATTLECRY] != 1) return;
            if (!(s is Minion bolner) || bolner.Zone != c.BoardZone) return;

            if (s[FirstBattlecryTurn] != g.Turn)
            {
                s[FirstBattlecryTurn] = g.Turn;
                s[FirstBattlecryAsset] = played.Card.AssetId;
            }
            LeagueBattlecry.Replay(g, c, Cards.FromAssetId(s[FirstBattlecryAsset]), bolner);
        }
    }
}
