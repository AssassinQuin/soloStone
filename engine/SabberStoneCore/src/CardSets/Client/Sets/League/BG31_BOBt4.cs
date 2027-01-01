using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class BobTheBartender
    {

        // 寻找三连（BG31_BOBt4）：抽一张随从牌（牌库里随机挑随从抽），再把它的两个复制放进手里。
        // 牌库里没有随从、或者抽上来时手牌满被烧掉，就什么都不给。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 67f4e6465dd8）。
        [LeagueCard("BG31_BOBt4", 117727, Version = "67f4e6465dd8")]
        internal static void ConfigureTriple(Card card)
        {
            Token(card);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var drawn = new EffectContext(g, c.Id, s.Id, t?.Id, k).DrawWhere(p => p is Minion);
                if (drawn == null) return;
                Generic.Copy(c, s, drawn, Zone.HAND);
                Generic.Copy(c, s, drawn, Zone.HAND);
            }) };
        }
    }
}
