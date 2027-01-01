// 铁锈特使拉斯维克斯的亡语和九种终极传说随从的效果。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class EnvoyRustwix
    {

        // 姆希凡 Prime（BT_136t，dbf 57782）：10 费 9/9 传说。「Taunt Choose One - Summon a 9/9 Fungal Giant with Taunt; or Rush.」
        // 嘲讽在定义里；两个选项牌照卡面顺序（守卫/冲锋），选项牌的行为在本文件下面。守卫 BT_136tt 的嘲讽、冲锋手 BT_136tt2
        // 的冲锋都在各自定义里，召唤即可。
        [LeagueCard("BT_136t", 57782, Version = "4d21c5cf728e")]
        internal static void ConfigureMsshiPrime(Card card)
        {
            card.Implemented = true;
            card.ChooseOne = true;
            card.ChooseOneOptions = new[] { "BT_136ta", "BT_136tb" };
        }
    }
}
