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
    /// <summary>
    /// 海盗藏品（BT_124，dbf 56512）：2 费法术。「抽一张武器牌。使其获得+1/+1。」
    /// 用引擎现成的 EffectContext.DrawWhere 从牌库里挑一张武器抽上来，没有武器就不抽（不吃疲劳）；
    /// 抽到的武器在手牌里挂附魔 BT_124e：攻击 +1、耐久 +1（武器的耐久是 DURABILITY 标签，
    /// 写法同上游加武器的耐久增益，如 GANGS 的武器附魔）。
    /// </summary>
    internal static partial class CorsairCache
    {
        internal const int DbfId = 56512;
        internal const int EnchantDbfId = 57943;
        internal const string EnchantId = "BT_124e";
    }
}
