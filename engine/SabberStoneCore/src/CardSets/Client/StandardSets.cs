using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>行为登记面：经标准模块登记通道（RegisterStandard，含 StandardModule = true）登记的可收集卡。
    /// 通道按现行系列组织，卡本身可来自窗口外的系列（EVENT 活动变体等）——比池窗口宽是刻意的。
    /// 不是卡池归属：池按版本派生（Loader.StandardSets，Card.PoolMode 读法）；读点问的都是
    /// 「有没有标准模块登记的行为」（DeckbuildingRules 的侧基资格闸、池目录的注册种类审计）。</summary>
    public static class StandardSets
    {
        private static readonly HashSet<string> Ids = new HashSet<string>(StringComparer.Ordinal);
        internal static void Record(Card card)
        {
            if (card.Collectible) Ids.Add(card.Id);
        }
        public static IReadOnlyList<string> CollectibleIds
        {
            get { _ = Cards.Count; return Array.AsReadOnly(Ids.OrderBy(id => id, StringComparer.Ordinal).ToArray()); }
        }
    }
}
