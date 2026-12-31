using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Model
{
    public partial class Game
    {
        internal void RetireBoardObject(BoardObject location, bool queueDeathrattle = true)
        {
            if (location.Zone == location.Controller.BoardZone)
            {
                location.Controller.BoardZone.Remove(location);
                location.ZonePosition = -1;
                // Free the slot and emit GRAVEYARD now; enchantment removal queues granted Deathrattles.
                location.Controller.GraveyardZone.MoveTo(location);
                Actions.GameCountersRules.CardDestroyed(location.Controller);
                location[GameTag.DAMAGE] = 0;
            }
            // Final charges free their slot now; GraveYard queues their Deathrattle after the recipe.
            if (!queueDeathrattle) return;
            if (!DeadBoardObjects.Remove(location)) return;
            if (location.Zone == location.Controller.GraveyardZone)
            {
                if (location.HasDeathrattle) location.ActivateTask(PowerActivation.DEATHRATTLE);
                location.Controller.GraveyardZone.RemoveEnchantments(location);
            }
        }

        private void ResolveMixedBoardDeaths()
        {
            var dead = DeadMinions.Cast<IPlayable>().Concat(DeadBoardObjects).OrderBy(p => p.OrderOfPlay).ToArray();
            foreach (BoardObject location in DeadBoardObjects)
                if (location.Zone == location.Controller.BoardZone) location.LastBoardPosition = location.ZonePosition;
            if (History) PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.DEATHS, 1, "", 0, 0));
            var deathCosts = DeadMinions.ToDictionary(m => m.Id, m => m.Cost);
            // 星舰：死时的攻血在进墓地（附魔会被清掉）之前记下，见 Game.GraveYard 同一处。
            var starshipStats = DeadMinions.ToDictionary(m => m.Id, m => (m.AttackDamage, m.BaseHealth));
            var deadOwners = new System.Collections.Generic.List<Controller>();   // 注能：见 Game.GraveYard
            foreach (IPlayable entity in dead)
            {
                if (entity is BoardObject location) { RetireBoardObject(location); continue; }
                var minion = (Minion)entity;
                Actions.CorpseRules.RecordDeath(minion);
                Actions.GameCountersRules.CardDestroyed(minion.Controller);
                Facts.Died(minion, deathCosts[minion.Id]);
                TriggerManager.OnDeathTrigger(minion);
                bool reborn = minion[GameTag.REBORN] == 1 && minion[GameTag.HAS_BEEN_REBORN] == 0;
                // 格子按零售口径记：出手顺序逐具离场，每具在离场那一刻按补位后的棋盘记（Game.GraveYard 同一处，
                // 高级规则书 § Where do Minions summoned by Deathrattles spawn? 第 2 条）；这里地标先离场也要重排随从的格子。
                minion.LastBoardPosition = minion.ZonePosition;
                minion.Zone.Remove(minion);
                if (minion.HasDeathrattle) minion.ActivateTask(PowerActivation.DEATHRATTLE);
                minion.Controller.GraveyardZone.Add(minion);
                minion.Controller.NumFriendlyMinionsThatDiedThisTurn++;
                CurrentPlayer.NumMinionsPlayerKilledThisTurn++;
                NumMinionsKilledThisTurn++;
                if (reborn) _rebornMinions.Add(minion);
                DeadMinions.Remove(minion);
                deadOwners.Add(minion.Controller);
            }
            Actions.HandProgressRules.AfterMinionDeaths(deadOwners);
            Actions.StarshipRules.AfterMinionDeaths(this, dead.OfType<Minion>(), starshipStats);
            if (History) PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }
    }
}
