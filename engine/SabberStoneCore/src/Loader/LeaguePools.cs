using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// 狂野联赛对局的随机池和发现池有哪些卡（docs/WILD_LEAGUE_TRACKER.md 的 T1b）。
    /// 标准池之外，只要一张卡可收集、有行为，它就进池；所以给一张联赛卡补上行为，它自动成为发现候选，没有名单要维护。
    /// 例外是游戏不许生成的卡（DeckbuildingRules.NeverGenerated：齐利亚斯豪华版3000型）。
    /// 放在 Loader 命名空间而不是 Model：快照的编号表按类型名自动发现 Model 下的类型，新加一个会挤动后面所有类型的编号
    /// （SnapshotSchema），录好的对局就对不上了。
    /// </summary>
    internal static class LeaguePools
    {
        /// <summary>已安装清单之外、进联赛池的卡，按资产编号升序。</summary>
        internal static IEnumerable<Card> Extras(OfflinePoolManifest installed)
        {
            var pinned = installed.Standard.Concat(installed.Past).ToArray();
            // 同一张卡的两个版本算一张（#225）：清单里已经有它的另一个版本，就不再加这一个。
            var identities = new HashSet<int>(pinned.Select(m => CardIdentity.OfDbf(m.DbfId)));
            var ids = new HashSet<string>(pinned.Select(m => m.CardId), StringComparer.Ordinal);
            // ExcludeFromLegacyRandomPools 在这里不当条件：它现在只是上游冻结数据自带的排除标记（tag 2936/4445，只读），
            // 不是“不进池”——联赛后补的卡由 Cards.InLegacyRandomPools 的账本管，卡文件的归属一律按版本派生（StandardSets）。
            // 2026-12-11（batch-18-deathknight）：补进来的卡之间也不许出同一张卡的两个版本
            // （RLK_706 和它的 CORE 重印都在注册表里、都有行为，谁都没被钉住过）；
            // 按资产编号升序走，同一身份留编号最小的那一个。
            var chosen = new List<Card>();
            foreach (Card c in Cards.All.Where(c => c.Collectible && c.Implemented && c.Type != CardType.HERO
                        // 英雄牌和任务不进随机池：上游的清单里也没有它们。
                        && !c.Tags.ContainsKey(GameTag.QUEST) && !identities.Contains(c.Identity) && !ids.Contains(c.Id)
                        && !Actions.DeckbuildingRules.NeverGenerated(c.Id))
                    .OrderBy(c => c.AssetId))
                if (identities.Add(c.Identity))
                    chosen.Add(c);
            return chosen;
        }

        /// <summary>由已安装的清单生成联赛清单：Standard 原样（校正卡换成校正后的数值），Past 接上 <see cref="Extras"/>。</summary>
        internal static OfflinePoolManifest Build(OfflinePoolManifest installed)
        {
            if (installed.Wild) throw new ArgumentException("The league manifest is built from the installed one.", nameof(installed));
            var extras = Extras(installed).Select(c => WithCorrection(new OfflinePoolPolicy.Member(c, "Past"))).ToArray();
            return new OfflinePoolManifest(installed,
                installed.Standard.Select(WithCorrection).ToArray(), installed.Past.Select(WithCorrection).Concat(extras).ToArray());
        }

        // 校正卡的成员用校正版：池按联赛数值筛选，发出的也是校正版。没校正的已安装成员原样，还是上游钉住的那一个对象。
        private static OfflinePoolPolicy.Member WithCorrection(OfflinePoolPolicy.Member member) =>
            LeagueFacts.TryGetCorrected(member.CardId, out var corrected) ? new OfflinePoolPolicy.Member(corrected, member) : member;
    }
}
