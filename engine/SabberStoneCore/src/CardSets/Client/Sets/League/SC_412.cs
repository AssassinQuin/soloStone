using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 恶火（SC_412，dbf 113855）：4 费 4/4 圣骑士稀有机械。「你的其他随从具有+1攻击力。（这局中你发射过星舰的话，变身。）」
    /// 光环覆盖本方战场、自己除外（输能模块同款），效果走它的附魔 SC_412e1。变身是卡侧的一行
    /// card.TransformAfterLaunch = "SC_412t"（Actions/StarshipRules）：主人发射星舰那一刻场上、手里的恶火
    /// 都变成恶蝠，之后从手里打出的进战场就是恶蝠（PlayCard 路径上的一次调用）；牌库里的副本不碰，
    /// 抽到手里之后也不会自己变——再打出去才变（这是简报定的读法，记在追踪表第 9 节）。
    /// </summary>
    internal static class Hellion
    {
        internal const string Hellbat = "SC_412t";
        internal const string Servos = "SC_412e1";
        internal const string SmarterServos = "SC_412e2";

        [LeagueCard("SC_412", 113855, Version = "3bfb643ffedf")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, Servos) };
            card.TransformAfterLaunch = Hellbat;
        }

        // 恶蝠（SC_412t，dbf 113858）：4 费 4/4 圣骑士稀有机械。「你的其他随从具有+2攻击力和突袭。」
        // 同款光环，效果走 SC_412e2；突袭照引擎给关键字的惯例用 SET（Ravitz 的光环给突袭同一条路）。
        [LeagueCard("SC_412t", 113858, Version = "9bdbbef3ff84")]
        internal static void ConfigureHellbat(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, SmarterServos) };
        }

        // 智能伺服器（SC_412e1，dbf 113856）：「+1攻击力。」恶火光环挂的附魔。
        [LeagueCard("SC_412e1", 113856, Version = "f2143b9330aa")]
        internal static void ConfigureServos(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1)) };
        }

        // 更智能的伺服器（SC_412e2，dbf 113857）：「+2攻击力和突袭。」恶蝠光环挂的附魔。
        [LeagueCard("SC_412e2", 113857, Version = "4b304079fcbc")]
        internal static void ConfigureSmarterServos(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Rush) };
        }
    }
}
