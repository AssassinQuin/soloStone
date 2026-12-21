using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// 准备状态：Grant 挂「准备」、Prepare 记费用折扣与回合标记、Reset 清账、Removing 撤回合标记，
    /// BlocksPlay 是出牌闸。三张挂附魔的 id 在目录 prepare-enchants（facts/league/catalogs/）声明，
    /// 本文件不点名卡牌 id。
    /// </summary>
    public static class PrepareRules
    {
        // Keep legacy CANT_PLAY handling unchanged outside this family.
        // 目录 prepare-enchants（facts/league/catalogs/）：准备机制三张挂附魔的角色→id，读点在
        // Grant/Prepare/Reset/Removing；id 装载即解析，缺行或不在卡表直接抛（proof 全炸）。
        private static readonly string GrantEnchantId = EnchantId("grant");
        private static readonly string DiscountEnchantId = EnchantId("discount");
        private static readonly string TurnMarkerEnchantId = EnchantId("turn-marker");

        private static string EnchantId(string role)
        {
            string id = Loader.Catalogs.StringMap("prepare-enchants").TryGetValue(role, out var row) ? row
                : throw new InvalidOperationException($"catalogs: prepare-enchants is missing the {role} row.");
            // 只借卡表做存在校验，返回的还是 id 字符串（读点用它比对/FromId）。
            _ = Cards.FromId(id) ?? throw new InvalidOperationException(
                $"catalogs: prepare-enchants/{role} id is not in the card table: {id}");
            return id;
        }
        internal static bool BlocksPlay(IPlayable source) => source[GameTag.PREPARING] != 0
            || (source[GameTag.PREPARED] != 0 && source[GameTag.CANT_PLAY] != 0);

        public static int ManaToSpend(IPlayable source) => source == null || source.Cost < 1 ? 0
            : Math.Min(source.Controller.RemainingMana, Math.Max(1, source.Cost - 1));

        public static void Grant(IPlayable target)
        {
            if (target[GameTag.PREPARE] != 0) return;
            Enchantment.GetInstance(target.Controller, target, target, Cards.FromId(GrantEnchantId));
            target[GameTag.PREPARE] = 1;
            target[GameTag.DECK_ACTION_COST] = 1;
        }

        internal static void Prepare(IPlayable source, int discount)
        {
            var enchant = Cards.FromId(DiscountEnchantId);
            Enchantment.GetInstance(source.Controller, source, source, enchant, discount);
            enchant.Power.Enchant.ActivateTo(source, discount);
            Enchantment.GetInstance(source.Controller, source, source, Cards.FromId(TurnMarkerEnchantId), source.Game.Turn);
            source[GameTag.PREPARED] = 1;
            source[GameTag.PREPARING] = 1;
            PublishRestriction(source);
        }

        internal static void CopyState(IPlayable source, IPlayable copy)
        {
            if (source[GameTag.PREPARE] == 0 && source[GameTag.PREPARED] == 0) return;
            foreach (var tag in new[] { GameTag.PREPARE, GameTag.DECK_ACTION_COST, GameTag.PREPARED, GameTag.PREPARING })
                copy[tag] = source[tag];
            PublishRestriction(copy);
        }

        internal static void Reset(IPlayable source)
        {
            if (source[GameTag.PREPARED] == 0) return;
            source[GameTag.PREPARED] = 0;
            foreach (var enchant in source.AppliedEnchantments?.Where(e => e.Card.Id == DiscountEnchantId || e.Card.Id == TurnMarkerEnchantId).ToArray()
                ?? Array.Empty<Enchantment>()) enchant.Remove();
        }

        internal static void Removing(Enchantment enchant)
        {
            if (enchant.Card.Id == TurnMarkerEnchantId)
            {
                enchant.Target[GameTag.PREPARING] = 0;
                PublishRestriction((IPlayable)enchant.Target);
            }
            else if (enchant.Card.Id == GrantEnchantId)
            {
                enchant.Target[GameTag.PREPARE] = enchant.Target.Card[GameTag.PREPARE];
                enchant.Target[GameTag.DECK_ACTION_COST] = enchant.Target.Card[GameTag.DECK_ACTION_COST];
            }
        }

        private static void PublishRestriction(IPlayable source)
        {
            if (source.Game.History)
                source.Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(source.Id, GameTag.CANT_PLAY, source[GameTag.CANT_PLAY]));
        }
    }
}
