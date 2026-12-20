using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 话痨奥术师（AV_222，dbf 67237）：5 费 3/4（数值来自 facts）。
    /// 「战吼：对所有其他随从造成 1 点伤害。如果有随从死亡，则重复此效果。」
    /// 每一轮给双方场上除自己以外的全部随从各打 1 点（不看法强，战吼伤害），
    /// 随后统一结算死亡（DamageTask 不当场处理死亡）；只要这一轮里两边的墓地变大了
    /// （有随从死掉，包括它触发的亡语又杀死的），就再来一轮，直到某一轮没有随从死亡为止。
    /// 保底 60 轮，防极端局面转不出去。
    /// </summary>
    internal static class SpammyArcanist
    {
        internal const int DbfId = 67237;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 fd9ccb7d5f61）。
        [LeagueCard("AV_222", 67237, Version = "fd9ccb7d5f61")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(RepeatSweep) };
        }

        private static int Graveyards(Game game) =>
            game.Player1.GraveyardZone.Count + game.Player2.GraveyardZone.Count;

        private static void RepeatSweep(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            int graves = Graveyards(game);
            for (int round = 0; round < 60; round++)
            {
                new DamageTask(1, EntityType.ALLMINIONS_NOSOURCE).Process(game, controller, source, target, stack);
                game.DeathProcessingAndAuraUpdate();
                if (game.State == State.COMPLETE || Graveyards(game) == graves) break;
                graves = Graveyards(game);
            }
        }
    }
}
