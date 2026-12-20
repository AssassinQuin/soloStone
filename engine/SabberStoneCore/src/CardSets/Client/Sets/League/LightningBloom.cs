using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 雷霆绽放（SCH_427）：「复原两个法力水晶。过载：（2）」
    /// 复原走引擎自己的 EffectContext.RefreshMana：把已用的法力减回去（不少于 0），
    /// 过载锁住的水晶不在这份“已用”里，所以复原不到它们。过载（2）来自定义里的 OVERLOAD 标签，
    /// 法术结算后由 Generic.OverloadBlock 结，这里不用再写。
    /// </summary>
    internal static class LightningBloom
    {
        internal const int DbfId = 60016;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 b264f3d5708e）。
        [LeagueCard("SCH_427", 60016, Version = "b264f3d5708e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => new EffectContext(g, c.Id, s.Id, t?.Id, k).RefreshMana(2))
            };
        }
    }
}
