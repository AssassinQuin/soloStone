using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 绒绒虎（TOY_811，dbf 103633）：3 费 3/2 野兽。「微型化。突袭，吸血，圣盾。」
    /// 微型化（Miniaturize）是从手牌打出时的效果（Actions/OnPlayRules）：打出来以后往手里加一张 1 费 1/1 的微型版 TOY_811t，
    /// 落在这张牌原来在手里的位置；不是从手牌打出来的（被召唤）就不加。突袭、吸血、圣盾来自定义标签。
    /// </summary>
    internal static class TigressPlushy
    {
        [LeagueCard("TOY_811", 103633, Version = "35b388b4c150")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.OnPlayAdds = new[] { "TOY_811t" };
        }

        // 微型绒绒虎（TOY_811t）：1 费 1/1，突袭，吸血，圣盾；没有微型化。
        [LeagueCard("TOY_811t", 103637, Version = "fe659047fb8d")]
        internal static void ConfigureMini(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
