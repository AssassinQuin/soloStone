using System.Collections.Generic;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    /// <summary>
    /// ACTIVATABLE_MINION（实机关键字，Hearthstone Wiki 的 N'Zoth, Dream's End 页关键字栏，2026-12-19 读）：
    /// 带它的随从被在对手回合召唤进场时不记召唤失调——实机日志的证据是同一「肮脏的老鼠」拽出来的两张卡，
    /// 恩佐斯，梦境之末（BE_017）进场即醒、残暴的恐龙统领（UNG_830）失调（重演库 game-2026_12_18_20_40_04-03
    /// 第 5 步对 game-2026_12_14_22_03_28-03 第 39 步，两个记录的当地方都是本地玩家、可信）。卡在自己的
    /// 文件里 Declare；规则只在 BoardZone.Add 的对手回合召唤那支问一句（自己回合的召唤没有证据，照旧失调）。
    /// </summary>
    public static class ActivatableRules
    {
        // 实体的 Card 是登记实例的同 ID 克隆（Entity.FromCard 过 MatchDefinitions.Resolve，经典格式的经典版卡、
        // 经典模式的作用域卡都换实例），按引用收不住：声明表按卡牌 ID 存（Declare 在装载时给的是登记实例）。
        private static readonly HashSet<string> Declared = new HashSet<string>();

        public static void Declare(Card card) => Declared.Add(card.Id);

        public static bool Is(Card card) => card != null && Declared.Contains(card.Id);
    }
}
