using SabberStoneCore.Enchants;
using System;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 乐坛灾星玛加萨（JAM_036，dbf 94822）：5 费 3/7。
    /// 「战吼：抽五张牌。将抽到的法术牌交给你的对手。」逐张抽（每张抽完看一眼对局是否已结束：
    /// 疲劳可能当场结束对局）；抽到的是法术且还在我手里就交给对手（手牌满时抽到的牌被烧掉，不算）——
    /// 从我的手牌移出，控制权照
    /// SwapRules.TransferController 的写法转给对手（附魔和抉择分支一起换边），
    /// 加进对手手牌（对手手牌满就进对手墓地），最后重算手牌费用光环。
    /// </summary>
    internal static class MagathaBaneOfMusic
    {
        internal const int DbfId = 94822;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ebe72acb0169）。
        [LeagueCard("JAM_036", 94822, Version = "ebe72acb0169")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(PlayFive) };
        }

        private static void PlayFive(Game game, Controller controller, IEntity source,
            IPlayable target, TaskStack stack)
        {
            Controller opponent = controller.Opponent;
            for (int i = 0; i < 5 && game.State != State.COMPLETE; i++)
            {
                IPlayable drawn = Generic.Draw(controller);
                if (drawn == null || game.State == State.COMPLETE) break;
                // 抽到的牌不一定还在手里：我的手牌满时它被烧掉（进了我的墓地），「抽到即施放」的牌也离开了手牌。
                // 被烧掉的牌不交给对手，留在墓地。
                if (!(drawn is Spell) || drawn.Zone != controller.HandZone) continue;
                controller.HandZone.Remove(drawn);
                drawn.Controller = opponent;
                drawn[GameTag.CONTROLLER] = opponent.PlayerId;
                foreach (Enchantment actor in drawn.AppliedEnchantments?.ToArray() ?? Array.Empty<Enchantment>())
                    actor.RebindController(opponent, refreshAuras: false);
                if (drawn.ChooseOnePlayables != null)
                    foreach (IPlayable option in drawn.ChooseOnePlayables) {
                        option.Zone?.Remove(option);
                        option.Controller = opponent;
                        option[GameTag.CONTROLLER] = opponent.PlayerId;
                        opponent.SetasideZone.Add(option);
                    }
                if (opponent.HandZone.IsFull) opponent.GraveyardZone.Add(drawn);
                else {
                    opponent.HandZone.Add(drawn);
                    foreach (var aura in opponent.HandZone.Auras.ToArray()) aura.EntityAdded(drawn);
                    drawn.Power?.Trigger?.Activate(drawn, TriggerActivation.HAND);
                }
                CostRules.RefreshHandAuras(game);
            }
        }
    }
}
