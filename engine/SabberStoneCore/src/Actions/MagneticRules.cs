// 磁力的落位和合并。出牌前按物理格判断宿主，普通磁力任务和手牌合并共用结算。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>按磁力部件的声明确定可吸附种族与合并效果。</summary>
    public static class MagneticRules
    {
        private static readonly Dictionary<int, GameTag> Bonuses = new();
        private static readonly Dictionary<int, Race> AdditionalHosts = new();

        /// <summary>声明除机械外还可接受该部件的种族。</summary>
        internal static void AllowHost(Card part, Race race) => AdditionalHosts[part.AssetId] = race;

        /// <summary>登记通过额外效果附魔授予关键词的磁力随从。</summary>
        internal static void DeclareBonus(Card card, GameTag keyword)
        {
            Bonuses[card.AssetId] = keyword;
            card.Power = new Power { PowerTask = new MagneticTask() };
            card.Implemented = true;
        }

        /// <summary>判断右邻卡牌的种族能否接受该磁力部件。</summary>
        public static bool Accepts(Card part, Card host) =>
            part?.Modular == true && host != null && (host.IsRace(Race.MECHANICAL)
                || AdditionalHosts.TryGetValue(part.AssetId, out var race) && host.IsRace(race));

        private static Card Enchantment(Card card) =>
            Cards.FromId(card.Id + "e") ?? Cards.FromId(card.Id + "e1");

        /// <summary>按出牌前的插入位置返回右侧可合并的机械，地标也占用物理格。</summary>
        internal static Minion Host(IPlayable source, int position)
        {
            if (!source.Card.Modular || source.Power?.PowerTask is not MagneticTask) return null;
            var board = source.Controller.BoardZone;
            if (position < 0 || position >= board.SlotCount || board.GetSlot(position) is not Minion host
                || host.Untouchable || host.IsDead || !Accepts(source.Card, host.Card)) return null;
            return Bonuses.ContainsKey(source.Card.AssetId) || Enchantment(source.Card)?.Power?.Enchant != null ? host : null;
        }

        /// <summary>判断满场时是否至少有一个可选的磁力位置。</summary>
        internal static bool HasHost(Minion source)
        {
            for (int i = 0; i < source.Controller.BoardZone.SlotCount; i++)
                if (Host(source, i) != null) return true;
            return false;
        }

        /// <summary>将来源随从的实际攻血和能力交给宿主，区域移动由调用者负责。</summary>
        internal static void Merge(Minion s, Minion t)
        {
            var game = s.Game;
            if (game.History) s[GameTag.TAG_SCRIPT_DATA_NUM_1] = t.Id;
            int attack = s.AttackDamage, health = s.BaseHealth;
            if (s.Zone == s.Controller.SetasideZone)
                foreach (var aura in s.Controller.BoardZone.Auras)
                    aura.AddMagneticStats(s, ref attack, ref health);
            if (Bonuses.TryGetValue(s.Card.AssetId, out var keyword))
            {
                Effects.Attack_N(attack).ApplyTo(t);
                Effects.Health_N(health).ApplyTo(t);
                BonusEffects.Give(t, s, keyword);
            }
            else
                Generic.AddEnchantmentBlock(game, Enchantment(s.Card), s, t, attack, health, 0);

            // 宿主已有触发时保留双方触发。
            if (s.Power.Trigger != null)
            {
                if (t.ActivatedTrigger != null)
                {
                    var aggregatedTrigger = new MultiTrigger(t.ActivatedTrigger, s.Power.Trigger);
                    t.ActivatedTrigger.Remove();
                    t.ActivatedTrigger = null;
                    aggregatedTrigger.Activate(t);
                }
                else
                {
                    s.Power.Trigger.Activate(t);
                }
            }
        }
    }
}
