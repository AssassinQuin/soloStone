using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace LeagueSim;

/// <summary>
/// 把引擎的可见状态和合法决定写成记录里的样子。写记录和比对记录用同一个函数：
/// 两边看到的东西一致，比对才有意义。
/// </summary>
public static class ReplayCapture
{
    /// <summary>日志里的幸运币 ID 和引擎自己的是同一张卡（replay-brief 记录格式）。</summary>
    public const string LogCoinId = "MUDAN_COIN1";
    public const string EngineCoinId = "GAME_005";

    public static bool SameCard(string a, string b) => a == b
        || (a == LogCoinId || a == EngineCoinId) && (b == LogCoinId || b == EngineCoinId);

    public static StateInfo CaptureState(Game game)
    {
        var state = new StateInfo { Turn = game.Turn };
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            var hero = player.Hero;
            var board = new List<MinionState>();
            foreach (IPlayable entity in player.BoardZone.Slots)
            {
                // BoardObject（地标）不是 Character，关键字旗标它都没有，一律当 false。
                Character character = entity as Character;
                bool location = entity is BoardObject;
                board.Add(new MinionState {
                    Card = entity.Card.Id,
                    Kind = location ? "LOCATION" : "MINION",
                    Attack = location ? 0 : ((Minion)entity).AttackDamage,
                    Health = location ? ((BoardObject)entity).Durability : ((Minion)entity).Health,
                    Pos = entity.ZonePosition + 1,
                    Taunt = character?.HasTaunt ?? false,
                    Shield = character?.HasDivineShield ?? false,
                    Stealth = character?.HasStealth ?? false,
                    Frozen = character?.IsFrozen ?? false,
                    Silenced = character?.IsSilenced ?? false,
                    Immune = character?.IsImmune ?? false,
                    Exhausted = entity.IsExhausted,
                    Reborn = entity[GameTag.REBORN] > 0,
                    Windfury = character?.HasWindfury ?? false
                });
            }
            var hand = new List<string>();
            var costs = new List<int?>();
            foreach (var card in player.HandZone)
            {
                hand.Add(card.Card.Id);
                costs.Add(card.Cost);
            }
            HeroPower power = player.Hero.HeroPower;
            Weapon weapon = player.Hero.Weapon;
            var playerState = new PlayerState {
                Mana = player.BaseMana,
                ManaLeft = player.RemainingMana,
                Hero = new HeroState {
                    Card = hero.Card.Id,
                    Attack = hero.AttackDamage,
                    Health = hero.Health,
                    Armor = hero.Armor,
                    Frozen = hero.IsFrozen,
                    Immune = hero.IsImmune
                },
                Board = board,
                Hand = hand,
                Costs = costs,
                Power = power == null ? null : new PowerState { Card = power.Card.Id, Used = power.IsExhausted },
                Weapon = weapon == null ? null
                    : new WeaponState { Card = weapon.Card.Id, Attack = weapon.AttackDamage, Durability = weapon.Durability },
                Deck = player.DeckZone.Count,
                Secrets = player.SecretZone.Count
            };
            if (player == game.Player1) state.P1 = playerState; else state.P2 = playerState;
        }
        return state;
    }

    /// <summary>英雄牌 ID 可能带皮肤后缀（HERO_07a）：基名是到第一段数字为止的部分。</summary>
    public static string BaseHeroId(string id)
    {
        int i = 0;
        while (i < id.Length && !char.IsDigit(id[i])) i++;
        while (i < id.Length && char.IsDigit(id[i])) i++;
        return i == 0 ? id : id.Substring(0, i);
    }

    /// <summary>
    /// E5：合法动作的多重集合，每项 [kind, card id]。英雄和英雄技能只按 kind 比（记录里可能是皮肤 ID），
    /// 结束回合不进表。只认局部玩家的 option / end_turn 步骤。
    /// </summary>
    public static string[][] LegalSignature(IReadOnlyList<PlayerTask> legal)
    {
        var items = new List<string[]>();
        foreach (var task in legal)
        {
            if (task is EndTurnTask) continue;
            string kind, id;
            switch (task)
            {
                case PlayCardTask play:
                    (kind, id) = SignatureOf(play.Source);
                    break;
                case TradeCardTask trade:
                    (kind, id) = SignatureOf(trade.Source);
                    break;
                case PrepareCardTask prepare:
                    (kind, id) = SignatureOf(prepare.Source);
                    break;
                case MinionAttackTask minionAttack:
                    (kind, id) = SignatureOf(minionAttack.Source);
                    break;
                case HeroAttackTask heroAttack:
                    kind = "HERO";
                    id = heroAttack.Controller.Hero.Card.Id;
                    break;
                case HeroPowerTask heroPower:
                    var power = heroPower.Source ?? heroPower.Controller.Hero.HeroPower;
                    kind = "HERO_POWER";
                    id = power.Card.Id;
                    break;
                case ActivateLocationTask location:
                    (kind, id) = SignatureOf(location.Source);
                    break;
                case ActivateOldGodTask oldGod:
                    (kind, id) = SignatureOf(oldGod.Source);
                    break;
                default:
                    continue;   // 别的任务类型不出现在合法清单里
            }
            items.Add(new[] { kind, id });
        }
        return items.ToArray();
    }

    private static (string Kind, string Id) SignatureOf(IPlayable source) =>
        source == null ? ("UNKNOWN", "") : (source.Card.Type.ToString(), source.Card.Id);

    /// <summary>人话版的一个合法动作，用于 mismatch 消息里的 legal were。</summary>
    public static string DescribeTask(PlayerTask task, Game game)
    {
        string actor = task.Controller == game.Player1 ? "p1" : "p2";
        switch (task)
        {
            case EndTurnTask:
                return $"{actor} END_TURN";
            case PlayCardTask play:
                return $"{actor} plays {play.Source.Card.Id}"
                    + (play.ActionTarget != null ? $" -> {DescribeEntity(play.ActionTarget, game)}" : "")
                    + (play.Source is Minion || play.Source is BoardObject ? $" @pos {play.ZonePosition}" : "");
            case TradeCardTask trade:
                return $"{actor} trades {trade.Source.Card.Id}";
            case PrepareCardTask prepare:
                return $"{actor} prepares {prepare.Source.Card.Id}";
            case MinionAttackTask minionAttack:
                return $"{actor} attacks {DescribeEntity(minionAttack.Source, game)} -> {DescribeEntity(minionAttack.ActionTarget, game)}";
            case HeroAttackTask heroAttack:
                return $"{actor} attacks HERO -> {DescribeEntity(heroAttack.ActionTarget, game)}";
            case HeroPowerTask heroPower:
                return $"{actor} POWER -> {(heroPower.ActionTarget != null ? DescribeEntity(heroPower.ActionTarget, game) : "-")}";
            case ActivateLocationTask location:
                return $"{actor} activates {DescribeEntity(location.Source, game)}"
                    + (location.ActionTarget != null ? $" -> {DescribeEntity(location.ActionTarget, game)}" : "");
            case ActivateOldGodTask oldGod:
                return $"{actor} activates {DescribeEntity(oldGod.Source, game)}";
            case ChooseTask choose:
                return $"{actor} chooses [{string.Join(", ", choose.Choices)}]";
            default:
                return task.PlayerTaskType.ToString();
        }
    }

    public static string DescribeEntity(IPlayable entity, Game game)
    {
        if (entity == null) return "-";
        string who = entity.Controller == game.Player1 ? "p1" : "p2";
        if (entity is Hero) return $"{who} hero";
        return $"{who} {entity.Card.Type} {entity.Card.Id}@{entity.ZonePosition + 1}";
    }
}
