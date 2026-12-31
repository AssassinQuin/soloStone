// 可发动技能的随从，供战场入场时区分召唤失调和技能可用性。
using System.Collections.Generic;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    /// <summary>古神与显式声明的随从在双方回合都可醒着入场，实际发动条件由各技能检查。</summary>
    public static class ActivatableRules
    {
        // 实体的 Card 是登记实例的同 ID 克隆（Entity.FromCard 过 MatchDefinitions.Resolve，经典格式的经典版卡、
        // 经典模式的作用域卡都换实例），按引用收不住：声明表按卡牌 ID 存（Declare 在装载时给的是登记实例）。
        private static readonly HashSet<string> Declared = new HashSet<string>();

        /// <summary>登记入场时不附加召唤失调的随从。</summary>
        public static void Declare(Card card) => Declared.Add(card.Id);

        /// <summary>按定义号识别可激活的随从，古神共用已有的本体清单。</summary>
        public static bool Is(Card card) => card != null
            && (Declared.Contains(card.Id) || System.Array.IndexOf(OldGodRules.Bodies, card.Id) >= 0);
    }
}
