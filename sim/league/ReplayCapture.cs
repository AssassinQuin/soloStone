using SabberStoneCore.Actions;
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
    /// <summary>
    /// 幸运币。引擎发给后手的是 GAME_005；日志里客户端有好几十种外观不同的幸运币（MUDAN_COIN1、DINO_COIN2、
    /// TTN_COIN2、CATA_COIN6、AT_COIN……卡表里名字都叫 The Coin），卡牌 ID 最后一段以 COIN 开头、后面只跟数字。
    /// 都是同一张牌。
    /// </summary>
    public const string EngineCoinId = "GAME_005";

    public static bool IsCoin(string id)
    {
        if (id == EngineCoinId) return true;
        if (id == null) return false;
        string last = id.Substring(id.LastIndexOf('_') + 1);
        return last.StartsWith("COIN", StringComparison.Ordinal) && last.Substring(4).All(char.IsDigit);
    }

    /// <summary>
    /// 同一张牌在日志里和在引擎注册表里不是同一个卡牌 ID。真实对局打出的末日仪式是 CS3_002，引擎登记的
    /// 是 Story_09_RitualofDoom（对手池的牌表也用它）。只在引擎确实没有记录里的那个 ID 时才换过去。
    /// </summary>
    private static readonly Dictionary<string, string> Renamed = new() { ["CS3_002"] = "Story_09_RitualofDoom" };

    private static readonly HashSet<string> Missing = new();

    private static bool InRegistry(string id)
    {
        // Cards.FromId 对没有的 ID 现在返回 null(别名表查完后仍没有的), 不再抛 KeyNotFoundException。
        if (Missing.Contains(id)) return false;
        if (Cards.FromId(id) != null) return true;
        Missing.Add(id);
        return false;
    }

    /// <summary>
    /// 记录里的卡牌 ID 换成引擎的那一个：幸运币的几种 ID、登记的名字不同的同一张牌都归到引擎的 ID 上。
    /// 比卡牌、找牌都先过这一道。
    /// </summary>
    public static string EngineId(string id)
    {
        if (string.IsNullOrEmpty(id)) return id;
        if (IsCoin(id)) return EngineCoinId;
        // 真实对局里组装奇利亚斯的实体 id 是画法框（TOY_330t5..t12），引擎组装出来的那张穿的是 TOY_330
        // 的定义（GeneratedDefinitionRules.Deluxe）：两边说的是同一张卡，比卡、找卡都按 TOY_330 认。
        if (id == DeckbuildingRules.Zilliax || DeckbuildingRules.IsZilliaxArt(id)) return DeckbuildingRules.Zilliax;
        return Renamed.TryGetValue(id, out string other) && !InRegistry(id) ? other : id;
    }

    public static bool SameCard(string a, string b) => a == b || EngineId(a) == EngineId(b);

    /// <summary>画/装饰变体折回引擎的权威 ID：真实对局里同卡的不同画版本以自己的 ID 出现（日志的牌表、
    /// 手牌、打出都点名它们）——白银之手新兵 CS2_101t2..t8 → CS2_101t，奇利亚斯豪华版的组装画框（引擎的
    /// IsZilliaxArt）→ TOY_330t5。已在引擎注册的 ID 是它自己的身份（如联赛白板 CS2_101t2），不折——和
    /// EngineId 里 Renamed 的 !InRegistry 守卫同一条规矩。模块带来的数值不在 ID 里（卡表三行同为占位），
    /// 折回后打出的随从由重演的状态对齐（Resync）按记录校正。</summary>
    public static string Cosmetic(string id)
    {
        if (string.IsNullOrEmpty(id) || InRegistry(id)) return id;
        if (id.StartsWith("CS2_101t", StringComparison.Ordinal) && id.Length > 8) return "CS2_101t";
        if (DeckbuildingRules.IsZilliaxArt(id)) return "TOY_330t5";
        return id;
    }

    /// <summary>记录里的卡牌 ID → 引擎的卡；引擎注册表里没有的返回 null（Cards.FromId 对没有的 ID 抛异常）。</summary>
    public static Card CardOf(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        string known = EngineId(id);
        if (Missing.Contains(known)) return null;
        try
        {
            return Cards.FromId(known);
        }
        catch (KeyNotFoundException)
        {
            Missing.Add(known);
            return null;
        }
    }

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
                // 日志的 secrets 数的是 SECRET 区里的全部实体（任务、任务线也在那个区）；引擎的
                // SecretZone.Count 只数经典奥秘，任务在单独的槽位里，所以数 OccupiedSecretSlots。
                Secrets = player.SecretZone.OccupiedSecretSlots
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
                // 满场或付不起出牌费用时仍可能锻造。记录按动作发生前的手牌身份列出它。
                case HandActionTask hand:
                    (kind, id) = SignatureOf(hand.Source);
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
                case TitanTask titan:
                    (kind, id) = SignatureOf(titan.Source);
                    break;
                case LaunchStarshipTask launch:
                    kind = "STARSHIP";
                    id = launch.Ship.Id;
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
            case TitanTask titan:
                return $"{actor} titan {DescribeEntity(titan.Source, game)} uses {titan.Ability.Id}"
                    + (titan.ActionTarget != null ? $" -> {DescribeEntity(titan.ActionTarget, game)}" : "");
            case LaunchStarshipTask launch:
                return $"{actor} launches {launch.Ship.Id}";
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
