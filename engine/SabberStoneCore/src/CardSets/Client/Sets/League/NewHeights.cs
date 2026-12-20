using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 攀上新高（VAC_949）：「将你的法力值上限提高3点，获得一个空的法力水晶。」
    /// 上限是控制者身上的 MAXRESOURCES：Generic.ChangeManaCrystal 和每回合开始长水晶（Game.MainRessources）都以它为顶。
    /// 先把上限抬 3 点，再照常长 1 个空水晶；之后每个自己的回合开始都会再长 1 个，直到新的上限。
    /// </summary>
    internal static class NewHeights
    {
        internal const int DbfId = 107891;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 541917c22015）。
        [LeagueCard("VAC_949", 107891, Version = "541917c22015")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new CustomTask((g, c, s, t, k) => {
                    c[GameTag.MAXRESOURCES] += 3;
                    Generic.ChangeManaCrystal(c, 1, false);
                })
            };
        }
    }
}
