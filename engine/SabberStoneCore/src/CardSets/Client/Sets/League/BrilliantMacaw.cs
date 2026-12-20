using SabberStoneCore.Enums;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 艳丽的金刚鹦鹉（DED_509）：「战吼：重复你使用的上一个战吼。」
    /// 从出牌历史（Controller.PlayHistory）往回找最后一条带战吼标签的牌，照 Shudderwock 的办法重演
    /// （LeagueBattlecry.Replay：新实体、随机合法目标、挂起的选择自动答）。
    /// 近似：金刚鹦鹉自己的「重复」不被再展开（上一个战吼是另一只金刚鹦鹉时什么都不做），
    /// 真实对局里这种嵌套由玩家自己选目标，模拟里没有意义。
    /// </summary>
    internal static class BrilliantMacaw
    {
        internal const int DbfId = 65619;
        internal const string Id = "DED_509";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 5bc85d945145）。
        [LeagueCard("DED_509", 65619, Version = "5bc85d945145")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(RepeatLast) };
        }

        private static void RepeatLast(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            for (int i = c.PlayHistory.Count - 1; i >= 0; i--)
            {
                var entry = c.PlayHistory[i];
                if (entry.SourceId == s.Id) continue;                       // 本尊自己这一次
                if (entry.SourceCard?[GameTag.BATTLECRY] != 1) continue;   // 不是战吼
                if (entry.SourceCard.Id == Id) continue;                   // 近似：不再展开金刚鹦鹉自己
                LeagueBattlecry.Replay(g, c, entry.SourceCard, (IPlayable)s);
                return;
            }
        }
    }
}
