// 搜索终选护栏。只读当前座可见的目标、战斗数值和固定直伤声明，不试跑真实暗手或牌库。
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace LeagueSim;

internal static class SearchSafety
{
    // 这里只计算公开的基础伤害，不把复杂脚本、随机伤害或治疗当成直伤。
    private static int Damage(Controller player, PlayerTask task, out Character target)
    {
        target = task.ActionTarget as Character;
        if (task.PlayerTaskType is PlayerTaskType.MINION_ATTACK or PlayerTaskType.HERO_ATTACK)
            return task.Source is Character attacker ? attacker.AttackDamage : 0;
        var card = task.PlayerTaskType switch
        {
            PlayerTaskType.HERO_POWER => player.Hero.HeroPower?.Card,
            PlayerTaskType.PLAY_CARD when task.Source?.Card.Type == CardType.SPELL => task.Source.Card,
            _ => null,
        };
        if (card?.Power?.PowerTask is not DamageTask { RandAmount: 0, Amount: > 0 } hit) return 0;
        if (hit.Type == EntityType.OP_HERO) target = player.Opponent.Hero;
        else if (hit.Type != EntityType.TARGET) return 0;
        return hit.Amount;
    }

    private static bool Dies(Character target, int damage) =>
        !target.IsImmune && !target.HasDivineShield && damage >= target.Health + target.Armor;

    private static bool Fatal(Controller player, PlayerTask task)
    {
        int damage = Damage(player, task, out var target);
        if (target == player.Hero) return damage > 0 && Dies(player.Hero, damage);
        return task.PlayerTaskType == PlayerTaskType.HERO_ATTACK && target is Minion defender
            && Dies(player.Hero, defender.AttackDamage);
    }

    /// <summary>保留正常树选，拒答时优先公开直伤斩杀，树无输出或直伤自杀时优先安全交换。</summary>
    internal static PlayerTask Select(Controller player, IReadOnlyList<PlayerTask> allowed, PlayerTask picked, bool refused)
    {
        bool keep = picked != null && !Fatal(player, picked);
        if (keep && !refused) return picked;
        PlayerTask best = null, develop = null, end = null, other = null;
        int bestScore = 0;
        foreach (PlayerTask task in allowed)
        {
            if (Fatal(player, task)) continue;
            int amount = Damage(player, task, out var target);
            if (amount > 0 && target == player.Opponent.Hero && player.Opponent.SecretZone.Count == 0
                && Dies(target, amount)) return task;
            if (keep) continue;
            if (task.PlayerTaskType == PlayerTaskType.END_TURN) end = task;
            // 没有攻击目标时，不能让合法列表首位的结束回合一直压住可下场的随从。
            if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source?.Card.Type == CardType.MINION
                && task.ActionTarget == null)
                develop ??= task;
            if (amount > 0 && target?.Controller == player) continue;
            other ??= task;
            if (amount <= 0 || target?.Controller != player.Opponent || target.IsImmune) continue;
            int score = 1;
            if (target is Minion victim && Dies(victim, amount))
            {
                bool losesAttacker = task.PlayerTaskType == PlayerTaskType.MINION_ATTACK && task.Source is Minion mine
                    && (Dies(mine, victim.AttackDamage) || victim.Poisonous && victim.AttackDamage > 0 && !mine.HasDivineShield);
                score = losesAttacker ? 2 : 3;
            }
            if (score > bestScore) { bestScore = score; best = task; }
        }
        return keep ? picked : best ?? develop ?? end ?? other ?? picked ?? allowed[0];
    }
}
