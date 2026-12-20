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
    /// <summary>
    /// 假面狂欢者（REV_015）：「突袭，亡语：召唤你牌库中另一个随从的 2/2 的复制。」
    /// 突袭来自定义里的 RUSH 标签。亡语从牌库里随机挑一张随从，召唤它的 2/2 复制，落位在
    /// 狂欢者原来的格子（EffectContext.DeathrattlePosition：死亡结算时它已离场，用的是最后的格子）。
    /// 「另一个随从」按官方补丁的说明只排除死亡的那张实体：死亡的是战场上的它自己，牌库里的每一张
    /// 随从（包括同名的另一张复制）都在候选里。场面满了就不召唤。
    /// </summary>
    internal static class MaskedReveler
    {
        internal const int DbfId = 79563;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 7ac75a46e217）。
        [LeagueCard("REV_015", 79563, Version = "7ac75a46e217")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new CustomTask(SummonCopy) };
        }

        private static void SummonCopy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var pool = controller.DeckZone.Where(p => p is Minion).ToArray();
            if (pool.Length == 0 || !(source is Minion dead)) return;
            var pick = pool[game.Random.Next(pool.Length)];
            game.OnRandomHappened(true);
            Generic.Copy(controller, dead, pick, Zone.PLAY,
                initialize: copy => Generic.AddEnchantmentBlock(game, Cards.FromId("REV_015t"), dead, copy),
                zonePosition: EffectContext.DeathrattlePosition(controller, dead));
        }

        // 变装（REV_015t）：复制变成 2/2。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 9a21bd03fc50）。
        [LeagueCard("REV_015t", 79564, Version = "9a21bd03fc50")]
        internal static void ConfigureCopy(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2)) };
        }
    }
}
